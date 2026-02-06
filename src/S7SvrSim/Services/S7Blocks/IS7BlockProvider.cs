using S7Svr.Simulator.ViewModels;
using System.Collections.Generic;

namespace S7SvrSim.Services.S7Blocks;

public interface IS7BlockProvider
{
    IS7Block GetMemoryBlockService();
    IS7Block GetDataBlockService(int dbIndex);
    IS7Block GetInputBlockService();
    IS7Block GetOutputBlockService();
}

public class S7BlockProvider : IS7BlockProvider
{
    private readonly IS7DataBlockService db;
    private readonly IS7MBlock mb;
    private readonly IS7IBlock ib;
    private readonly IS7QBlock qb;

    private Dictionary<int, IS7Block> DataBlocks { get; } = new Dictionary<int, IS7Block>();

    public S7BlockProvider(IS7DataBlockService db, IS7MBlock mb, IS7IBlock ib, IS7QBlock qb)
    {
        this.db = db;
        this.mb = mb;
        this.ib = ib;
        this.qb = qb;
    }

    // 可能存在的问题：一直在添加，没有对 DB 配置中不存在的索引进行删除，可能会导致额外的内存占用
    public IS7Block GetDataBlockService(int dbIndex)
    {
        if (DataBlocks.TryGetValue(dbIndex, out IS7Block dataBlock))
        {
            return dataBlock;
        }

        var newBlock = new S7DBlock(db, dbIndex);
        DataBlocks.Add(dbIndex, newBlock);
        return DataBlocks[dbIndex];
    }


    public IS7Block GetMemoryBlockService()
    {
        return mb;
    }

    public IS7Block GetInputBlockService()
    {
        return ib;
    }

    public IS7Block GetOutputBlockService()
    {
        return qb;
    }
}
