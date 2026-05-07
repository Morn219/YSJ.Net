using System;
using System.Buffers;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace YSJ.Net.P2P
{
    public static class TURNClient
    {
        public static async Task<Socket> LinkAsync(EndPoint endPoint,Guid id, CancellationToken token)
        {
            Socket socket = new(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(endPoint, token);
                using var owner = MemoryPool<byte>.Shared.Rent(16);
                id.TryWriteBytes(owner.Memory.Span);
                await socket.SendAsync(owner.Memory[..16], token);
                int count = 0;
                while (count < 16)
                {
                    int temcount = await socket.ReceiveAsync(owner.Memory, token);
                    if (temcount == 0)
                    {
                        socket.Dispose();
                        throw new ObjectDisposedException(nameof(socket));

                    }
                    count += temcount;
                }
                if (count > 16)
                {
                    socket.Dispose();
                    throw new ObjectDisposedException(nameof(socket));
                }
                if (id != new Guid(owner.Memory.Span[..16]))
                {
                    socket.Dispose();
                    throw new ObjectDisposedException(nameof(socket));
                }
                return socket;
            }
            catch (Exception)
            {
                socket.Dispose();
                throw;
            }
        }

        public static  Task<Socket> LinkAsync(EndPoint endPoint, ReadOnlySpan<byte> id, CancellationToken token)
        {
            return LinkAsync(endPoint, new Guid(MD5.HashData(id)), token);
        }
    }
}
