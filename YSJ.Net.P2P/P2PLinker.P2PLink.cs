using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;

namespace YSJ.Net.P2P
{
    public sealed partial class P2PLinker
    {
        
        class P2PLink(PublicInfo publicInfo, Guid id, TaskCompletionSource<Socket> source,CancellationToken token) : SafeMessageClient(publicInfo, 1024)
        {
            static Exception s_exception = new("打洞超时");
            IPEndPoint? _self;
            IPEndPoint? _remote;
            int _role;

            public async Task Go(EndPoint endPoint)
            {

                await ConnectAsync(endPoint);
                var owner = MemoryPool<byte>.Shared.Rent(16);
                id.TryWriteBytes(owner.Memory.Span);
                await SendMessageAsync(owner.Memory[..16]);
                await Task.Delay(1000 * 10,token);
                Dispose();
            }

          
            protected override Task OnReceiveMessage(Memory<byte> message)
            {

                _role = message.Span[0];
                if (!(_role == 0 || _role == 1))
                {
                    Dispose();
                    return Task.CompletedTask;
                }

                try
                {
                    _self = ((IPEndPoint)Socket!.LocalEndPoint!);


                    _remote = IPEndPoint.FromBytes(message.Span[1..]);
                }
                catch (Exception e) { source.TrySetException(e); }

                Dispose();
                return Task.CompletedTask;
            }
            protected override async void OnClosed()
            {
                if (_remote is null)
                {
                    if (token.IsCancellationRequested) source.TrySetCanceled();
                    else source.TrySetException(s_exception);
                    return;
                }

                Socket? socket=null;
                try
                {
                    socket = new(_self!.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                    socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    socket.Bind(new IPEndPoint((_self!.AddressFamily==AddressFamily.InterNetworkV6)?IPAddress.IPv6Any: IPAddress.Any, _self.Port));
                    socket.Listen(1);
                }
                catch (Exception e)
                {
                    socket?.Close();
                    source.TrySetException(e);
                    return;
                }
                Socket? socket1 = null;
                Exception? tem = null;
                try
                {
                    socket1= new(_remote.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                    await socket1.ConnectAsync(_remote);
                }
                catch (Exception e)
                {
                    socket1?.Close();
                    tem = e;
                    socket1 = null;
                }
                Socket? socket2 = null;
                try
                {
                
                        _ = await Task.WhenAny(Task.Delay(9000), Task.Run(async () =>
                        {
                            socket2 = await socket.AcceptAsync();
                        }));
       
                }
                catch (Exception e)
                {
                    var s = e;
                }
                finally
                {
                    socket.Close();
                }
                if (_role == 0)
                {
                    if (socket1 is not null)
                    {
                        socket2?.Dispose();
                        try
                        {
                            source.SetResult(socket1);
                        }
                        catch (Exception)
                        {
                            socket1.Dispose();
                        }
                        return;
                    }
                    else
                    {
                        if (socket2 is not null)
                        {
                            try
                            {
                                source.SetResult(socket2);
                            }
                            catch (Exception)
                            {
                                socket2.Dispose();
                            }
                            return;
                        }
                        else
                        {
                            source.TrySetException(tem!);
                            return;
                        }
                    }
                }
                else
                {
                    if (socket2 is not null)
                    {
                        socket1?.Dispose();
                        try
                        {
                            source.SetResult(socket2);
                        }
                        catch (Exception)
                        {
                            socket2.Dispose();
                        }
                        return;
                    }
                    else
                    {
                        if (socket1 is not null)
                        {
                            try
                            {
                                source.SetResult(socket1);
                            }
                            catch (Exception)
                            {
                                socket1.Dispose();
                            }
                            return;
                        }
                        else
                        {
                            source.TrySetException(tem!);
                            return;
                        }
                    }
                }
            }
        }
    }
}
