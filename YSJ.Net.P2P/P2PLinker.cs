using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace YSJ.Net.P2P
{
    public sealed partial class P2PLinker(PublicInfo publicInfo, EndPoint linkEndPoint) : SafeMessageClient(publicInfo, 1024)
    {

        readonly ConcurrentDictionary<Guid, (TaskCompletionSource<Socket>,CancellationToken)> _tasks = [];
        readonly PublicInfo _publicInfo = publicInfo;
        readonly EndPoint _linkEndPoint = linkEndPoint;

        volatile int _isDisposed;
        public bool IsDisposed => _isDisposed == 1;
        public async  Task<Socket> LinkAsync(Guid id,CancellationToken cancellationToken=default)
        {
            var taskSource = new TaskCompletionSource<Socket>();
            if (cancellationToken != default)
            {
                cancellationToken.Register(() =>
                {
                    CancelLink(id);
                    taskSource.TrySetCanceled();
                });
            }
           
            lock (_tasks)
            {
                if (_isDisposed == 1)
                {
                    throw new TaskCanceledException();
                }
                if (!_tasks.TryAdd(id,(taskSource,cancellationToken)))
                {
                    throw new ArgumentOutOfRangeException(nameof(id));
                }
            }
            using var bufferOwner = MemoryPool<byte>.Shared.Rent(17);
            var buffer = bufferOwner.Memory.Span;
            buffer[0] = 1;
            id.TryWriteBytes(buffer[1..]);

            await SendMessageAsync(bufferOwner.Memory[..17]);
            
            var socket= await taskSource.Task;
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            return socket;
        }

        public Task<Socket> LinkAsync(ReadOnlySpan<byte> id, CancellationToken cancellationToken = default)
        {
            return LinkAsync(new Guid(MD5.HashData(id)), cancellationToken);
        }

        public async void CancelLink(params Guid[] ids)
        {
            using var owner = MemoryPool<byte>.Shared.Rent(16 * ids.Length + 1);
            var buffer = owner.Memory.Span;
            buffer[0] = 2;
            int index = 1;
            foreach (var i in ids)
            {
                if (_tasks.TryRemove(i, out var source))
                {
                    source.Item1.TrySetCanceled();
                    i.TryWriteBytes(buffer[index..]);
                    index += 16;
                }
            }
            if (index > 1)
            {
                await SendMessageAsync(owner.Memory[..index]);
            }
        }

     
        protected override async Task OnReceiveMessage(Memory<byte> message)
        {
          
            if (message.Span.Length != 17||message.Span[0] != 1 )
            {
                Dispose();
                return;
            }

            var guid = new Guid(message.Span[1..]);

            if (_tasks.TryRemove(guid, out var source))
            {
             
                if (source.Item2.IsCancellationRequested)
                {
                    source.Item1.TrySetCanceled();
                    return;
                }
            
                P2PLink link = new(_publicInfo,guid,source.Item1,source.Item2);   
            
                await link.Go(_linkEndPoint);    
                if (source.Item2 != default)
                {
                    source.Item2.Register(() =>
                    {
                        link.Dispose();
                    });
                }
                return;
            }
            else
            {
                return;
            }
        }
        protected override void OnClosed()
        {
            lock (_tasks)
            {
                _isDisposed = 1;
                foreach (var i in _tasks) i.Value.Item1.TrySetCanceled();
            }

            base.OnClosed();
        }
    }

  
}
