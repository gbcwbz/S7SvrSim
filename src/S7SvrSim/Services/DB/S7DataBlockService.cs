using FutureTech.Snap7;
using MediatR;
using Microsoft.Extensions.Logging;
using S7SvrSim.ViewModels;
using Splat;
using System;
using System.Linq;

namespace S7Svr.Simulator.ViewModels;

public class S7DataBlockService : IS7DataBlockService
{
    private readonly RunningSnap7ServerVM _runningVM;
    private readonly MsgLoggerVM _loggerVM;
    private readonly ILogger<IS7DataBlockService> _logger;
    protected virtual IMediator _mediator { get; set; }
    protected virtual FutureTech.Snap7.S7Server S7Server { get; set; }

    public S7DataBlockService(IMediator mediator, ILogger<IS7DataBlockService> logger)
    {
        this._mediator = mediator;
        this._runningVM = Locator.Current.GetRequiredService<RunningSnap7ServerVM>();
        this._loggerVM = Locator.Current.GetRequiredService<MsgLoggerVM>();
        this._logger = logger;
    }

    private RunningServerItem GetConfig(int dbNumber)
    {
        var config = _runningVM.RunningsItems.Where(i => i.AreaKind == AreaKind.DB && i.BlockNumber == dbNumber).FirstOrDefault();
        return config ?? throw new ArgumentException($"DBNumber={dbNumber} 不存在！", nameof(dbNumber));
    }

    private static void ValidatePosition(byte[] buffer, int pos, int requiredBytes, string operation)
    {
        if (pos < 0)
            throw new ArgumentOutOfRangeException(nameof(pos), $"{operation}: position cannot be negative (pos={pos}).");
        if (pos + requiredBytes > buffer.Length)
            throw new ArgumentOutOfRangeException(nameof(pos), $"{operation}: position {pos} with {requiredBytes} byte(s) exceeds buffer length {buffer.Length}.");
    }

    #region Byte
    public byte ReadByte(int dbNumber, int pos)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 1, nameof(ReadByte));
        var val = S7.GetByteAt(buffer, pos);
        return val;
    }


    public void WriteByte(int dbNumber, int pos, byte value)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 1, nameof(WriteByte));
        S7.SetByteAt(buffer, pos, value);
    }
    #endregion

    #region Short
    public short ReadShort(int dbNumber, int pos)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 2, nameof(ReadShort));
        var val = S7.GetIntAt(buffer, pos);
        return (short)val;
    }


    public void WriteShort(int dbNumber, int pos, short value)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 2, nameof(WriteShort));
        S7.SetIntAt(buffer, pos, value);
    }
    #endregion

    #region Bit
    public bool ReadBit(int dbNumber, int offset, byte bit)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, offset, 1, nameof(ReadBit));
        var x = S7.GetBitAt(buffer, offset, bit);
        return x;
    }


    public void WriteBit(int dbNumber, int offset, byte bit, bool flag)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, offset, 1, nameof(WriteBit));
        S7.SetBitAt(ref buffer, offset, bit, flag);
    }
    #endregion

    #region String
    public void WriteString(int dbNumber, int offset, int maxlen, string str)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, offset, 2, nameof(WriteString));
        S7.SetStringAt(buffer, offset, maxlen, str);
    }

    public string ReadString(int dbNumber, int offset)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, offset, 2, nameof(ReadString));
        var str = S7.GetStringAt(buffer, offset);
        return str;
    }
    #endregion

    #region Real
    public void WriteReal(int dbNumber, int pos, float real)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 4, nameof(WriteReal));
        S7.SetRealAt(buffer, pos, real);
    }

    public float ReadReal(int dbNumber, int pos)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 4, nameof(ReadReal));
        var real = S7.GetRealAt(buffer, pos);
        return real;
    }

    #endregion

    #region LReal
    public void WriteLReal(int dbNumber, int pos, double real)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 8, nameof(WriteLReal));
        S7.SetLRealAt(buffer, pos, real);
    }

    public double ReadLReal(int dbNumber, int pos)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 8, nameof(ReadLReal));
        var real = S7.GetLRealAt(buffer, pos);
        return real;
    }

    #endregion

    #region ulong
    public ulong ReadULong(int dbNumber, int pos)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 8, nameof(ReadULong));
        var val = S7.GetULIntAt(buffer, pos);
        return val;
    }


    public void WriteULong(int dbNumber, int pos, ulong value)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 8, nameof(WriteULong));
        S7.SetULintAt(buffer, pos, value);
    }
    #endregion

    #region ushort
    public ushort ReadUShort(int dbNumber, int pos)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 2, nameof(ReadUShort));
        var val = S7.GetUIntAt(buffer, pos);
        return val;
    }

    public void WriteUShort(int dbNumber, int pos, ushort value)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 2, nameof(WriteUShort));
        S7.SetUIntAt(buffer, pos, value);
    }
    #endregion

    #region uint32
    public uint ReadUInt32(int dbNumber, int pos)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 4, nameof(ReadUInt32));
        var val = S7.GetUDIntAt(buffer, pos);
        return val;
    }

    public void WriteUInt32(int dbNumber, int pos, uint value)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 4, nameof(WriteUInt32));
        S7.SetUDIntAt(buffer, pos, value);
    }
    #endregion

    #region int32(DInt)
    public int ReadInt(int dbNumber, int pos)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 4, nameof(ReadInt));
        var val = S7.GetDIntAt(buffer, pos);
        return val;
    }

    public void WriteInt(int dbNumber, int pos, int value)
    {
        var config = GetConfig(dbNumber);
        var buffer = config.Bytes;
        ValidatePosition(buffer, pos, 4, nameof(WriteInt));
        S7.SetDIntAt(buffer, pos, value);
    }


    #endregion
}
