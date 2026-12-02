using System;
using System.Collections.Generic;
using System.Linq;

namespace Illu.Inventory
{
    /// <summary>管理一个背包中的物品、数量和格子位置。在游戏主线程使用。</summary>
    public sealed class Inventory
    {
        #region 内部数据

        /// <summary>按物品编号保存可堆叠物品。同种物品可在不同区域各放一堆。</summary>
        private Dictionary<string, List<InventoryEntry>> stackItems =
            new Dictionary<string, List<InventoryEntry>>(StringComparer.Ordinal);

        /// <summary>按实例编号保存每件不可堆叠物品。</summary>
        private readonly Dictionary<Guid, InventoryEntry> itemInstances =
            new Dictionary<Guid, InventoryEntry>();

        /// <summary>存放格子上的条目。同一块区域的格子引用同一个条目。</summary>
        private InventoryEntry[,] slots;

        /// <summary>排序比较期间阻止调用方再次修改背包。</summary>
        private bool isSorting;

        #endregion

        #region 外部读取

        /// <summary>背包的总行数。</summary>
        public int Rows => slots.GetLength(0);

        /// <summary>背包的总列数。</summary>
        public int Columns => slots.GetLength(1);

        #endregion

        #region 初始化相关

        /// <summary>创建指定行列数的空背包。</summary>
        /// <param name="rows">背包的总行数，必须大于 0。</param>
        /// <param name="columns">背包的总列数，必须大于 0。</param>
        public Inventory(int rows, int columns)
        {
            if (rows <= 0)
                throw new ArgumentOutOfRangeException(nameof(rows));

            if (columns <= 0)
                throw new ArgumentOutOfRangeException(nameof(columns));

            slots = new InventoryEntry[rows, columns];
        }

        #endregion

        #region 增加和删除

        /// <summary>把物品加入已有堆叠，或找一块空位创建新堆叠。</summary>
        /// <param name="itemId">可堆叠物品的种类编号。</param>
        /// <param name="quantity">本次放入的数量。</param>
        /// <param name="rowSpan">整堆物品占用的行数。</param>
        /// <param name="columnSpan">整堆物品占用的列数。</param>
        /// <returns>成功放入全部数量时返回 true。</returns>
        public bool TryAdd(string itemId, int quantity, int rowSpan, int columnSpan)
        {
            return TryAddStack(itemId, quantity, rowSpan, columnSpan, null);
        }

        /// <summary>在指定的空闲区域创建一堆物品。</summary>
        /// <param name="itemId">可堆叠物品的种类编号。</param>
        /// <param name="quantity">本次放入的数量。</param>
        /// <param name="rowSpan">整堆物品占用的行数。</param>
        /// <param name="columnSpan">整堆物品占用的列数。</param>
        /// <param name="row">占用区域左上角的行号，从 0 开始。</param>
        /// <param name="column">占用区域左上角的列号，从 0 开始。</param>
        /// <returns>指定位置成功放入全部数量时返回 true。</returns>
        public bool TryAdd(string itemId, int quantity, int rowSpan, int columnSpan, int row, int column)
        {
            return TryAddStack(itemId, quantity, rowSpan, columnSpan, (row, column));
        }

        /// <summary>找一块空位放入一件独立的物品实例。</summary>
        /// <param name="item">要放入的实例，提供固定编号和占格尺寸。</param>
        /// <returns>找到空位且实例首次加入时返回 true。</returns>
        public bool TryAdd(IInventoryItemInstance item)
        {
            return TryAddInstance(item, null);
        }

        /// <summary>把一件独立的物品实例放到指定位置。</summary>
        /// <param name="item">要放入的实例，提供固定编号和占格尺寸。</param>
        /// <param name="row">占用区域左上角的行号，从 0 开始。</param>
        /// <param name="column">占用区域左上角的列号，从 0 开始。</param>
        /// <returns>指定区域可用且实例首次加入时返回 true。</returns>
        public bool TryAdd(IInventoryItemInstance item, int row, int column)
        {
            return TryAddInstance(item, (row, column));
        }

        /// <summary>按从上到下、从左到右的顺序从同种物品中扣除数量。</summary>
        /// <param name="itemId">要扣除的物品种类编号。</param>
        /// <param name="quantity">本次拿走的数量。</param>
        /// <returns>成功扣除全部数量时返回 true。</returns>
        public bool TryRemove(string itemId, int quantity)
        {
            if (isSorting || itemId == null || quantity <= 0)
                return false;

            if (!stackItems.TryGetValue(itemId, out List<InventoryEntry> entries) ||
                entries.Sum(entry => (long)entry.Quantity) < quantity)
                return false;

            // 先查清总量，再分堆扣除。用副本移动到下一堆，扣空的堆可以直接删除。
            InventoryEntry[] orderedEntries = entries.OrderBy(entry => entry.Row).ThenBy(entry => entry.Column).ToArray();
            foreach (InventoryEntry entry in orderedEntries)
            {
                int removed = Math.Min(entry.Quantity, quantity);
                RemoveFromStack(entry, removed);
                quantity -= removed;
                if (quantity == 0)
                    break;
            }

            return true;
        }

        /// <summary>取出指定的物品实例，腾出它占用的整块区域。</summary>
        /// <param name="instanceId">要取出的实例编号。</param>
        /// <returns>找到并取出该件物品时返回 true。</returns>
        public bool TryRemove(Guid instanceId)
        {
            if (isSorting)
                return false;

            if (!TryFind(instanceId, out InventoryEntry entry))
                return false;

            itemInstances.Remove(instanceId);
            FillArea(slots, entry.Row, entry.Column, entry.RowSpan, entry.ColumnSpan, null);
            return true;
        }

        /// <summary>从指定格子取出堆叠物品或装备。点到物品覆盖的任意一格均可取出。</summary>
        /// <param name="row">要取物的格子行号，从 0 开始。</param>
        /// <param name="column">要取物的格子列号，从 0 开始。</param>
        /// <param name="quantity">要取出的数量，默认为 1。取出装备时数量须为 1。</param>
        /// <returns>指定格子上的物品成功取出全部所需数量时返回 true。</returns>
        public bool TryRemove(int row, int column, int quantity = 1)
        {
            if (isSorting || quantity <= 0)
                return false;

            if (!TryGetSlot(row, column, out InventoryEntry entry))
                return false;

            if (entry.InstanceId.HasValue)
                return quantity == 1 && TryRemove(entry.InstanceId.Value);

            if (entry.Quantity < quantity)
                return false;

            RemoveFromStack(entry, quantity);
            return true;
        }

        #endregion

        #region 查找和排序

        /// <summary>按种类编号精确查找该种物品的所有堆叠。</summary>
        /// <param name="itemId">要查找的物品种类编号，区分大小写。</param>
        /// <param name="entries">找到时给出包含各堆条目的列表副本。</param>
        /// <returns>背包里有该种物品时返回 true。</returns>
        public bool TryFind(string itemId, out IReadOnlyList<InventoryEntry> entries)
        {
            if (itemId == null)
            {
                entries = Array.Empty<InventoryEntry>();
                return false;
            }

            if (!stackItems.TryGetValue(itemId, out List<InventoryEntry> matchingEntries))
            {
                entries = Array.Empty<InventoryEntry>();
                return false;
            }

            entries = matchingEntries.ToArray();
            return true;
        }

        /// <summary>按实例编号精确查找一件不可堆叠物品。</summary>
        /// <param name="instanceId">要查找的实例编号。</param>
        /// <param name="entry">找到时给出该件物品的条目。</param>
        /// <returns>背包里有这件物品时返回 true。</returns>
        public bool TryFind(Guid instanceId, out InventoryEntry entry)
        {
            return itemInstances.TryGetValue(instanceId, out entry);
        }

        /// <summary>读取一个格子上的条目，点到物品覆盖的任意一格均可获取。</summary>
        /// <param name="row">要读取的行号，从 0 开始。</param>
        /// <param name="column">要读取的列号，从 0 开始。</param>
        /// <param name="entry">格子被占用时给出对应条目。</param>
        /// <returns>坐标有效且格子上有物品时返回 true。</returns>
        public bool TryGetSlot(int row, int column, out InventoryEntry entry)
        {
            if (row < 0 || row >= Rows || column < 0 || column >= Columns)
            {
                entry = null;
                return false;
            }

            entry = slots[row, column];
            return entry != null;
        }

        /// <summary>合并同种同尺寸的堆叠，再按给定顺序摆放物品。</summary>
        /// <param name="comparison">比较两个条目的排序规则。堆叠数量取合并后的值。</param>
        /// <returns>合并后的物品全部摆放成功时返回 true。</returns>
        public bool TrySort(Comparison<InventoryEntry> comparison)
        {
            if (isSorting || comparison == null)
                return false;

            isSorting = true;
            try
            {
                return RepackSlots(comparison);
            }
            finally
            {
                isSorting = false;
            }
        }

        /// <summary>调用排序入口，合并可堆叠物品并重新摆放。</summary>
        /// <param name="comparison">调用方提供的比较规则。</param>
        /// <returns>新布局可以完整摆放时返回 true。</returns>
        public bool TryOrganize(Comparison<InventoryEntry> comparison)
        {
            return TrySort(comparison);
        }

        #endregion

        #region 放入内部操作

        /// <summary>合并同种堆叠，或确定位置后创建新堆叠。</summary>
        /// <param name="itemId">可堆叠物品的种类编号。</param>
        /// <param name="quantity">本次放入的数量。</param>
        /// <param name="rowSpan">整堆物品占用的行数。</param>
        /// <param name="columnSpan">整堆物品占用的列数。</param>
        /// <param name="position">指定区域的左上角位置。为 null 时使用已有堆叠或自动找空位。</param>
        /// <returns>成功放入全部数量时返回 true。</returns>
        private bool TryAddStack(
            string itemId, int quantity, int rowSpan, int columnSpan, (int Row, int Column)? position)
        {
            if (isSorting || string.IsNullOrWhiteSpace(itemId) || quantity <= 0 || rowSpan <= 0 || columnSpan <= 0)
                return false;

            if (!position.HasValue && stackItems.TryGetValue(itemId, out List<InventoryEntry> entries))
            {
                InventoryEntry existing = entries.Find(entry => entry.RowSpan == rowSpan && entry.ColumnSpan == columnSpan);
                if (existing == null)
                    return false;

                if (quantity > int.MaxValue - existing.Quantity)
                    return false;

                existing.Quantity += quantity;
                return true;
            }

            if (!TryGetPlacement(position, rowSpan, columnSpan, out int row, out int column))
                return false;

            // 找齐空格后，再登记字典和格子。
            InventoryEntry entry = new InventoryEntry(itemId, quantity, rowSpan, columnSpan, row, column, null);
            AddStackEntry(stackItems, entry);
            FillArea(slots, row, column, rowSpan, columnSpan, entry);
            return true;
        }

        /// <summary>确定位置后放入一件首次加入背包的物品实例。</summary>
        /// <param name="item">要放入的实例。</param>
        /// <param name="position">指定区域的左上角位置。为 null 时自动找空位。</param>
        /// <returns>成功登记实例并填入格子时返回 true。</returns>
        private bool TryAddInstance(IInventoryItemInstance item, (int Row, int Column)? position)
        {
            if (isSorting || item == null)
                return false;

            string itemId = item.ItemId;
            Guid instanceId = item.InstanceId;
            int rowSpan = item.RowSpan;
            int columnSpan = item.ColumnSpan;
            if (string.IsNullOrWhiteSpace(itemId) || instanceId == Guid.Empty || rowSpan <= 0 || columnSpan <= 0)
                return false;

            if (itemInstances.ContainsKey(instanceId))
                return false;

            if (!TryGetPlacement(position, rowSpan, columnSpan, out int row, out int column))
                return false;

            InventoryEntry entry = new InventoryEntry(itemId, 1, rowSpan, columnSpan, row, column, item);
            itemInstances.Add(instanceId, entry);
            FillArea(slots, row, column, rowSpan, columnSpan, entry);
            return true;
        }

        /// <summary>确认指定区域是否可用，或自动找出第一块足够大的空位。</summary>
        /// <param name="position">指定区域的左上角位置。为 null 时自动搜索。</param>
        /// <param name="rowSpan">所需的连续行数。</param>
        /// <param name="columnSpan">所需的连续列数。</param>
        /// <param name="row">成功时给出区域左上角的行号。</param>
        /// <param name="column">成功时给出区域左上角的列号。</param>
        /// <returns>找到可放入物品的区域时返回 true。</returns>
        private bool TryGetPlacement((int Row, int Column)? position, int rowSpan, int columnSpan, out int row, out int column)
        {
            if (!position.HasValue)
                return TryFindSpace(slots, rowSpan, columnSpan, out row, out column);

            (row, column) = position.Value;
            if (row < 0 || row > Rows - rowSpan || column < 0 || column > Columns - columnSpan)
                return false;

            return IsAreaEmpty(slots, row, column, rowSpan, columnSpan);
        }

        #endregion

        #region 堆叠内部操作

        /// <summary>把新堆加入该种物品的列表。</summary>
        /// <param name="index">按物品编号分组的字典。</param>
        /// <param name="entry">要登记的堆叠条目。</param>
        private static void AddStackEntry(Dictionary<string, List<InventoryEntry>> index, InventoryEntry entry)
        {
            if (!index.TryGetValue(entry.ItemId, out List<InventoryEntry> entries))
            {
                entries = new List<InventoryEntry>();
                index.Add(entry.ItemId, entries);
            }

            entries.Add(entry);
        }

        /// <summary>从一个已确认数量充足的堆叠中扣除物品。</summary>
        /// <param name="entry">要扣除物品的堆叠条目。</param>
        /// <param name="quantity">本次扣除的数量。</param>
        private void RemoveFromStack(InventoryEntry entry, int quantity)
        {
            entry.Quantity -= quantity;
            if (entry.Quantity > 0)
                return;

            List<InventoryEntry> entries = stackItems[entry.ItemId];
            entries.Remove(entry);
            if (entries.Count == 0)
                stackItems.Remove(entry.ItemId);

            FillArea(slots, entry.Row, entry.Column, entry.RowSpan, entry.ColumnSpan, null);
        }

        /// <summary>为排序计算同种同尺寸的堆叠合并后的数量。</summary>
        /// <param name="entries">按原格子顺序枚举的条目。</param>
        /// <returns>每组要保留的原条目，以及比较排序时读取的条目。</returns>
        private static IEnumerable<(InventoryEntry Original, InventoryEntry Candidate)> MergeStacks(
            IEnumerable<InventoryEntry> entries)
        {
            var groups = new Dictionary<(string ItemId, int RowSpan, int ColumnSpan), int>();
            var merged = new List<(InventoryEntry Original, InventoryEntry Candidate)>();
            foreach (InventoryEntry entry in entries)
            {
                if (entry.InstanceId.HasValue)
                {
                    merged.Add((entry, entry));
                    continue;
                }

                var key = (entry.ItemId, entry.RowSpan, entry.ColumnSpan);
                if (groups.TryGetValue(key, out int index) && entry.Quantity <= int.MaxValue - merged[index].Candidate.Quantity)
                {
                    var (original, candidate) = merged[index];
                    // 第一次合并时创建比较用的副本，试摆放结束前可以安全累加。
                    if (ReferenceEquals(original, candidate))
                    {
                        candidate = new InventoryEntry(original.ItemId, original.Quantity, original.RowSpan, original.ColumnSpan,
                            original.Row, original.Column, null);
                        merged[index] = (original, candidate);
                    }

                    candidate.Quantity += entry.Quantity;
                    continue;
                }

                groups[key] = merged.Count;
                merged.Add((entry, entry));
            }

            return merged;
        }

        #endregion

        #region 格子内部操作

        /// <summary>合并可堆叠物品，排序后尝试重新摆放。</summary>
        /// <param name="comparison">调用方提供的比较规则。</param>
        /// <returns>新布局可以完整摆放时返回 true。</returns>
        private bool RepackSlots(Comparison<InventoryEntry> comparison)
        {
            InventoryEntry[,] sortedSlots = new InventoryEntry[Rows, Columns];
            var placements = new List<(InventoryEntry Entry, int Row, int Column, int Quantity)>();
            var sortedStacks = new Dictionary<string, List<InventoryEntry>>(StringComparer.Ordinal);
            var mergedEntries = MergeStacks(GetEntriesInSlotOrder());

            // OrderBy 在两个条目排位相同时保留它们原先的先后顺序。
            var sortedEntries = mergedEntries.OrderBy(pair => pair.Candidate, Comparer<InventoryEntry>.Create(comparison));
            foreach (var (entry, candidate) in sortedEntries)
            {
                if (!TryFindSpace(sortedSlots, entry.RowSpan, entry.ColumnSpan, out int row, out int column))
                    return false;

                FillArea(sortedSlots, row, column, entry.RowSpan, entry.ColumnSpan, entry);
                placements.Add((entry, row, column, candidate.Quantity));
                if (!entry.InstanceId.HasValue)
                    AddStackEntry(sortedStacks, entry);
            }

            // 全部摆放成功后，再更新保留的原条目、格子和堆叠字典。
            foreach (var placement in placements)
            {
                placement.Entry.Row = placement.Row;
                placement.Entry.Column = placement.Column;
                placement.Entry.Quantity = placement.Quantity;
            }

            slots = sortedSlots;
            stackItems = sortedStacks;
            return true;
        }

        /// <summary>按从上到下、从左到右的顺序读取物品。</summary>
        /// <returns>每块占位区域的左上角产生一个条目。</returns>
        private IEnumerable<InventoryEntry> GetEntriesInSlotOrder()
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    InventoryEntry entry = slots[row, column];
                    // 多格物品的左上角只经过一次。
                    if (entry != null && entry.Row == row && entry.Column == column)
                        yield return entry;
                }
            }
        }

        /// <summary>找出第一块能按给定行列数容纳物品的空位。</summary>
        /// <param name="grid">要搜索的格子数组。</param>
        /// <param name="rowSpan">所需的连续行数。</param>
        /// <param name="columnSpan">所需的连续列数。</param>
        /// <param name="row">找到时给出空位左上角的行号。</param>
        /// <param name="column">找到时给出空位左上角的列号。</param>
        /// <returns>有足够的连续空格时返回 true。</returns>
        private static bool TryFindSpace(InventoryEntry[,] grid, int rowSpan, int columnSpan, out int row, out int column)
        {
            // 只检查整个长方形都能落在背包内的起点。
            int lastRow = grid.GetLength(0) - rowSpan;
            int lastColumn = grid.GetLength(1) - columnSpan;
            for (row = 0; row <= lastRow; row++)
            {
                for (column = 0; column <= lastColumn; column++)
                {
                    if (IsAreaEmpty(grid, row, column, rowSpan, columnSpan))
                        return true;
                }
            }

            row = -1;
            column = -1;
            return false;
        }

        /// <summary>检查一块区域内的格子是否全部为空。</summary>
        /// <param name="grid">要检查的格子数组。</param>
        /// <param name="row">区域左上角的行号。</param>
        /// <param name="column">区域左上角的列号。</param>
        /// <param name="rowSpan">区域占用的行数。</param>
        /// <param name="columnSpan">区域占用的列数。</param>
        /// <returns>区域内每个格子都为空时返回 true。</returns>
        private static bool IsAreaEmpty(InventoryEntry[,] grid, int row, int column, int rowSpan, int columnSpan)
        {
            for (int cellRow = row; cellRow < row + rowSpan; cellRow++)
            {
                for (int cellColumn = column; cellColumn < column + columnSpan; cellColumn++)
                {
                    if (grid[cellRow, cellColumn] != null)
                        return false;
                }
            }

            return true;
        }

        /// <summary>给一块区域内的每个格子写入同一个条目。</summary>
        /// <param name="grid">要写入的格子数组。</param>
        /// <param name="row">区域左上角的行号。</param>
        /// <param name="column">区域左上角的列号。</param>
        /// <param name="rowSpan">区域占用的行数。</param>
        /// <param name="columnSpan">区域占用的列数。</param>
        /// <param name="entry">要写入的条目。清空区域时传 null。</param>
        private static void FillArea(InventoryEntry[,] grid, int row, int column, int rowSpan, int columnSpan, InventoryEntry entry)
        {
            for (int cellRow = row; cellRow < row + rowSpan; cellRow++)
            {
                for (int cellColumn = column; cellColumn < column + columnSpan; cellColumn++)
                {
                    grid[cellRow, cellColumn] = entry;
                }
            }
        }

        #endregion
    }
}
