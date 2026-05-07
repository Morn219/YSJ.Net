using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

namespace YSJ.Net.P2P
{
    public interface IP2PStream 
    {
        ValueTask<int> ReadAsync(Memory<byte> buffer);
        Task WriteAsync(Memory<byte> data);
        /// <summary>
        /// 
        /// </summary>
        /// <param name="isActive">主动请求关闭为true，接到对方关闭请求或者异常则为false</param>
        void Dispose(bool isActive);
    }

    public sealed class P2PSocket(Socket socket) : IP2PStream
    {
        public void Dispose(bool isActive)
        {
            if (isActive)
            {
                try
                {
                    socket.Shutdown(SocketShutdown.Send);
                }
                catch (Exception)
                {
                    socket.Dispose();
                }
            }
            else
            {
                socket.Dispose();
            }

        }

        public ValueTask<int> ReadAsync(Memory<byte> buffer)
        {
            return socket.ReceiveAsync(buffer);
        }

        public async  Task WriteAsync(Memory<byte> data)
        {
            await socket.SendAsync(data);
        }
    }

}
