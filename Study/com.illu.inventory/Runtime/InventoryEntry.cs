using System;

namespace Illu.Inventory
{
    /// <summary>记录一堆物品或一件装备在背包中的数量、尺寸和位置。</summary>
    public sealed class InventoryEntry
    {
        #region 外部读取

        /// <summary>物品种类的编号。</summary>
        public string ItemId { get; }

        /// <summary>装备的实例编号。可堆叠物品没有实例编号。</summary>
        public Guid? InstanceId { get; }

        /// <summary>当前堆叠数量。不可堆叠物品的数量为 1。</summary>
        public int Quantity { get; internal set; }

        /// <summary>物品占用的行数。</summary>
        public int RowSpan { get; }

        /// <summary>物品占用的列数。</summary>
        public int ColumnSpan { get; }

        /// <summary>占格区域左上角的行号，从 0 开始。</summary>
        public int Row { get; internal set; }

        /// <summary>占格区域左上角的列号，从 0 开始。</summary>
        public int Column { get; internal set; }

        /// <summary>不可堆叠的物品实例。堆叠条目在这里返回 null。</summary>
        public IInventoryItemInstance Instance { get; }

        #endregion

        #region 初始化相关

        /// <summary>创建字典和格子共同引用的物品条目。</summary>
        /// <param name="itemId">物品种类的编号。</param>
        /// <param name="quantity">初始数量。</param>
        /// <param name="rowSpan">物品占用的行数。</param>
        /// <param name="columnSpan">物品占用的列数。</param>
        /// <param name="row">占格区域左上角的行号。</param>
        /// <param name="column">占格区域左上角的列号。</param>
        /// <param name="instance">不可堆叠的物品实例。堆叠物品传 null。</param>
        internal InventoryEntry(
            string itemId, int quantity, int rowSpan, int columnSpan, int row, int column, IInventoryItemInstance instance)
        {
            ItemId = itemId;
            Quantity = quantity;
            RowSpan = rowSpan;
            ColumnSpan = columnSpan;
            Row = row;
            Column = column;
            Instance = instance;
            InstanceId = instance?.InstanceId;
        }

        #endregion
    }
}
