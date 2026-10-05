using System;
using System.Text;

namespace S7SvrSim.Services;

/// <summary>PLC STRING layout; lengths count single-byte characters, excluding the header.</summary>
public static class PlcStringCodec
{
    public const int MaxLength = 254;

    public static int HeaderSize(PlcModel model) => model == PlcModel.S7200Smart ? 1 : 2;

    public static int StorageSize(PlcModel model, int maxLength) => checked(maxLength + HeaderSize(model));

    public static string Read(byte[] buffer, int offset, PlcModel model)
    {
        var headerSize = HeaderSize(model);
        ValidateRange(buffer, offset, headerSize);
        var length = buffer[offset + headerSize - 1];
        if (length > MaxLength || (headerSize == 2 && length > buffer[offset]))
        {
            throw new ArgumentException("字符串长度头无效。", nameof(buffer));
        }
        ValidateRange(buffer, offset, headerSize + length);
        return Encoding.ASCII.GetString(buffer, offset + headerSize, length);
    }

    public static void Write(byte[] buffer, int offset, int maxLength, string value, PlcModel model)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        if (maxLength < 0 || maxLength > MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(maxLength), "最大字符串长度必须在 0~254 字节之间（不含长度头）。");
        }
        var bytes = Encoding.ASCII.GetBytes(value);
        if (bytes.Length > maxLength)
        {
            throw new ArgumentException("字符串内容超过配置的最大长度。", nameof(value));
        }
        var headerSize = HeaderSize(model);
        ValidateRange(buffer, offset, StorageSize(model, maxLength));
        if (headerSize == 2) buffer[offset] = (byte)maxLength;
        buffer[offset + headerSize - 1] = (byte)bytes.Length;
        Buffer.BlockCopy(bytes, 0, buffer, offset + headerSize, bytes.Length);
    }

    private static void ValidateRange(byte[] buffer, int offset, int count)
    {
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (offset < 0 || offset > buffer.Length || count > buffer.Length - offset)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "字符串超出区域的内存范围。");
        }
    }
}
