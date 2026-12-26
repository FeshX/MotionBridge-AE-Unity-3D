using System;
using System.IO;

namespace FeshX.MotionBridge.Editor.Bundle
{
    /// <summary>只读取 PNG 头，用来核对尺寸与色彩类型，不解码像素。</summary>
    public static class PngHeader
    {
        private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        public static bool TryRead(string path, out int width, out int height, out int colorType, out string error)
        {
            width = 0;
            height = 0;
            colorType = 0;
            error = null;

            byte[] buffer;
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    if (stream.Length < 33)
                    {
                        error = MBText.T("文件过短，不是有效的 PNG");
                        return false;
                    }

                    buffer = new byte[33];
                    int read = stream.Read(buffer, 0, buffer.Length);
                    if (read != buffer.Length)
                    {
                        error = MBText.T("读取 PNG 头失败");
                        return false;
                    }
                }
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }

            for (int i = 0; i < Signature.Length; i++)
            {
                if (buffer[i] != Signature[i])
                {
                    error = MBText.T("PNG 签名不匹配");
                    return false;
                }
            }

            if (buffer[12] != 'I' || buffer[13] != 'H' || buffer[14] != 'D' || buffer[15] != 'R')
            {
                error = MBText.T("缺少 IHDR 块");
                return false;
            }

            width = ReadInt32BigEndian(buffer, 16);
            height = ReadInt32BigEndian(buffer, 20);

            if (width <= 0 || height <= 0)
            {
                error = MBText.T("PNG 尺寸非法：") + width + "x" + height;
                return false;
            }

            colorType = buffer[25];
            return true;
        }

        private static int ReadInt32BigEndian(byte[] buffer, int offset)
        {
            return (buffer[offset] << 24) | (buffer[offset + 1] << 16) | (buffer[offset + 2] << 8) | buffer[offset + 3];
        }
    }
}
