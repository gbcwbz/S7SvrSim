using MediatR;
using Microsoft.Extensions.Logging;
using S7Svr.Simulator.Messages;
using S7SvrSim.ViewModels;
using Splat;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace S7Svr.Simulator.ViewModels;

internal class S7ServerService : IDisposable, IS7ServerService
{
    private readonly RunningSnap7ServerVM _runningVM;
    private readonly MsgLoggerVM _loggerVM;
    private readonly ILogger<S7DataBlockService> _logger;
    protected virtual IMediator _mediator { get; set; }
    protected virtual FutureTech.Snap7.S7Server S7Server { get; set; }
    private FutureTech.Snap7.S7Server.TSrvRWAreaCallback _rwAreaCallback;

    public S7ServerService(IMediator mediator, ILogger<S7DataBlockService> logger)
    {
        this._mediator = mediator;
        this._runningVM = Locator.Current.GetRequiredService<RunningSnap7ServerVM>();
        this._loggerVM = Locator.Current.GetRequiredService<MsgLoggerVM>();
        this._logger = logger;
    }


    public async Task StartServerAsync()
    {
        try
        {
            this.S7Server = new FutureTech.Snap7.S7Server();

            if (_runningVM.AreaConfigs == null)
            {
                var msg = new MessageNotification() { Message = "当前 DBConfigs 为 NULL !" };
                await this._mediator.Publish(msg);
                return;
            }

            _runningVM.Clear();

            foreach (var area in _runningVM.AreaConfigs)
            {
                var buffer = new byte[area.BlockSize];
                _runningVM.Add(new RunningServerItem
                {
                    AreaKind = area.AreaKind,
                    BlockNumber = area.BlockNumber,
                    BlockSize = area.BlockSize,
                    Bytes = buffer,
                });
                switch (area.AreaKind)
                {
                    case AreaKind.DB:
                        this.S7Server.RegisterArea(FutureTech.Snap7.S7Server.srvAreaDB, area.BlockNumber, ref buffer, area.BlockSize);
                        break;
                    case AreaKind.MB:
                        this.S7Server.RegisterArea(FutureTech.Snap7.S7Server.srvAreaMK, area.BlockNumber, ref buffer, area.BlockSize);
                        break;
                    case AreaKind.IB:
                        this.S7Server.RegisterArea(FutureTech.Snap7.S7Server.srvAreaPE, area.BlockNumber, ref buffer, area.BlockSize);
                        break;
                    case AreaKind.QB:
                        this.S7Server.RegisterArea(FutureTech.Snap7.S7Server.srvAreaPA, area.BlockNumber, ref buffer, area.BlockSize);
                        break;
                    default:
                        throw new NotImplementedException($"未知的区域类型={area}");
                }
            }
            if (Math.Max(_runningVM.MinResponseDelayMs, _runningVM.MaxResponseDelayMs) > 0)
            {
                this._rwAreaCallback = HandleRWArea;
                this.S7Server.SetRWAreaCallBack(this._rwAreaCallback, IntPtr.Zero);
            }
            this.S7Server.StartTo(_runningVM.IpAddress);

            this._loggerVM.AddLogMsg(new LogMessage(DateTime.Now, Microsoft.Extensions.Logging.LogLevel.Information,
                $"[+]服务启动... PLC={_runningVM.PlcModels.First(m => m.Key == _runningVM.PlcModel).Value}，{_runningVM.StringFormatDescription}，响应延迟={_runningVM.MinResponseDelayMs}~{_runningVM.MaxResponseDelayMs}ms"));
        }
        catch (Exception ex)
        {
            var msg = $"启动服务器出错：{ex.Message}";
            this._logger.LogError(msg);
            await this._mediator.Publish(new MessageNotification
            {
                Message = msg
            });
        }
    }

    public async Task StopServerAsync()
    {
        try
        {
            this.S7Server?.Stop();
            this.S7Server = null;
            this._rwAreaCallback = null;
            this._loggerVM.AddLogMsg(new LogMessage(DateTime.Now, Microsoft.Extensions.Logging.LogLevel.Information, "[!]服务停止..."));
        }
        catch (Exception ex)
        {
            var msg = $"停止服务器出错：{ex.Message}";
            this._logger.LogError(msg);
            await this._mediator.Publish(new MessageNotification { Message = msg });
        }
    }

    public void Dispose()
    {
        _ = this.StopServerAsync();
    }

    private int HandleRWArea(
        IntPtr usrPtr,
        int sender,
        int operation,
        ref FutureTech.Snap7.S7Consts.S7Tag tag,
        ref FutureTech.Snap7.S7Server.RWBuffer buffer)
    {
        ApplyResponseDelay();

        var item = FindRunningItem(tag.Area, tag.DBNumber);
        if (item == null)
        {
            return FutureTech.Snap7.S7Server.evrErrAreaNotFound;
        }

        var start = GetByteStart(tag);
        var count = GetByteCount(tag);
        if (start < 0 || count < 0 || start + count > item.Bytes.Length)
        {
            return FutureTech.Snap7.S7Server.evrErrOutOfRange;
        }

        if (operation == FutureTech.Snap7.S7Server.OperationRead)
        {
            if (tag.WordLen == FutureTech.Snap7.S7Server.S7WLBit)
            {
                buffer.Data ??= new byte[count];
                if (buffer.Data.Length < count)
                {
                    buffer.Data = new byte[count];
                }

                Array.Clear(buffer.Data, 0, count);
                CopyBits(item.Bytes, tag.Start, buffer.Data, 0, tag.Size);
                return FutureTech.Snap7.S7Server.evrNoError;
            }

            buffer.Data ??= new byte[count];
            if (buffer.Data.Length < count)
            {
                buffer.Data = new byte[count];
            }

            Buffer.BlockCopy(item.Bytes, start, buffer.Data, 0, count);
            return FutureTech.Snap7.S7Server.evrNoError;
        }

        if (operation == FutureTech.Snap7.S7Server.OperationWrite)
        {
            if (buffer.Data == null || buffer.Data.Length < count)
            {
                return FutureTech.Snap7.S7Server.evrDataSizeMismatch;
            }

            if (tag.WordLen == FutureTech.Snap7.S7Server.S7WLBit)
            {
                CopyBits(buffer.Data, 0, item.Bytes, tag.Start, tag.Size);
                return FutureTech.Snap7.S7Server.evrNoError;
            }

            Buffer.BlockCopy(buffer.Data, 0, item.Bytes, start, count);
            return FutureTech.Snap7.S7Server.evrNoError;
        }

        return FutureTech.Snap7.S7Server.evrNotImplemented;
    }

    private void ApplyResponseDelay()
    {
        var minMs = Math.Max(0, _runningVM.MinResponseDelayMs);
        var maxMs = Math.Max(minMs, _runningVM.MaxResponseDelayMs);
        if (maxMs <= 0)
        {
            return;
        }

        var delayMs = minMs == maxMs ? minMs : Random.Shared.Next(minMs, maxMs + 1);
        Thread.Sleep(delayMs);
    }

    private RunningServerItem FindRunningItem(int s7Area, int dbNumber)
    {
        return s7Area switch
        {
            FutureTech.Snap7.S7Server.S7AreaDB => _runningVM.RunningsItems.FirstOrDefault(i => i.AreaKind == AreaKind.DB && i.BlockNumber == dbNumber),
            FutureTech.Snap7.S7Server.S7AreaMK => _runningVM.RunningsItems.FirstOrDefault(i => i.AreaKind == AreaKind.MB),
            FutureTech.Snap7.S7Server.S7AreaPE => _runningVM.RunningsItems.FirstOrDefault(i => i.AreaKind == AreaKind.IB),
            FutureTech.Snap7.S7Server.S7AreaPA => _runningVM.RunningsItems.FirstOrDefault(i => i.AreaKind == AreaKind.QB),
            _ => null,
        };
    }

    private static int GetByteStart(FutureTech.Snap7.S7Consts.S7Tag tag)
    {
        return tag.WordLen == FutureTech.Snap7.S7Server.S7WLBit ? tag.Start / 8 : tag.Start;
    }

    private static int GetByteCount(FutureTech.Snap7.S7Consts.S7Tag tag)
    {
        return tag.WordLen switch
        {
            FutureTech.Snap7.S7Server.S7WLBit => Math.Max(1, (tag.Size + 7) / 8),
            FutureTech.Snap7.S7Server.S7WLByte => tag.Size,
            FutureTech.Snap7.S7Server.S7WLWord => tag.Size * 2,
            FutureTech.Snap7.S7Server.S7WLDWord => tag.Size * 4,
            FutureTech.Snap7.S7Server.S7WLReal => tag.Size * 4,
            FutureTech.Snap7.S7Server.S7WLCounter => tag.Size * 2,
            FutureTech.Snap7.S7Server.S7WLTimer => tag.Size * 2,
            _ => tag.Size,
        };
    }

    private static void CopyBits(byte[] source, int sourceBitStart, byte[] target, int targetBitStart, int bitCount)
    {
        for (var bitIndex = 0; bitIndex < bitCount; bitIndex++)
        {
            var sourceBitAddress = sourceBitStart + bitIndex;
            var targetBitAddress = targetBitStart + bitIndex;
            var sourceByteIndex = sourceBitAddress / 8;
            var sourceBitIndex = sourceBitAddress % 8;
            var targetByteIndex = targetBitAddress / 8;
            var targetBitIndex = targetBitAddress % 8;
            var flag = (source[sourceByteIndex] & (1 << sourceBitIndex)) != 0;

            if (flag)
            {
                target[targetByteIndex] = (byte)(target[targetByteIndex] | (1 << targetBitIndex));
            }
            else
            {
                target[targetByteIndex] = (byte)(target[targetByteIndex] & ~(1 << targetBitIndex));
            }
        }
    }
}
