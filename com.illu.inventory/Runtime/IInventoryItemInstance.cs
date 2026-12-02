using System;

namespace Illu.Inventory
{
    /// <summary>提供一件不可堆叠物品的编号和占格尺寸。</summary>
    public interface IInventoryItemInstance
    {
        /// <summary>物品种类的固定编号。多件同种物品可以共用这个编号。</summary>
        string ItemId { get; }

        /// <summary>这件物品独有的固定编号。新建物品时可以用 Guid.NewGuid() 生成。</summary>
        Guid InstanceId { get; }

        /// <summary>物品占用的行数。</summary>
        int RowSpan { get; }

        /// <summary>物品占用的列数。</summary>
        int ColumnSpan { get; }
    }
}
