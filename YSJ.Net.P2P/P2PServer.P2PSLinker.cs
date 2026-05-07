using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using YSJ.Net;




namespace YSJ.Net.P2P
{
    public static partial class P2PServer
    {
        static readonly ConcurrentDictionary<Guid, (P2PSLinker, TCPSAEA.SafeMessageSAEA<P2PSLinker>.SafeMessageConsole)> s_guids = [];
        static readonly ConcurrentDictionary<Guid,TCPSAEA.SafeMessageSAEA<P2PSLink>.SafeMessageConsole> s_readyGuids = [];
        sealed class P2PSLinker : TCPSAEA.SafeMessageSAEA<P2PSLinker>
        {
            SafeMessageConsole _console;
            readonly ConcurrentDictionary<Guid,object?> _guids = [];

           

            /// <summary>
            /// 一个消息只能包含一个guid
            /// </summary>
            /// <param name="data"></param>
            bool TryMatch(Guid guid,[NotNullWhen(true)]out P2PSLinker? linker, [NotNullWhen(true)]out TCPSAEA.SafeMessageSAEA<P2PSLinker>.SafeMessageConsole? console)
            {
                while (true)
                {
                    if (s_guids.TryAdd(guid,(this, _console)))
                    {
                        _guids.TryAdd(guid,null);
                        linker = null;
                        console = null;
                        return false;
                    }
                    else
                    {
                        if (s_guids.TryRemove(guid, out var value))
                        {
                            if (value.Item1 == this)
                            {
                                continue;
                            }
                           value.Item1._guids.TryRemove(guid,out _);
                            linker = value.Item1;
                            console= value.Item2;
                            return true;
                        }
                        else
                        {
                            continue;
                        }
                    }
                }
            }

            void Guids_Remove_2(ReadOnlySpan<byte> data)
            {
                for (int i = 0; i < data.Length; i += 16)
                {
                    var guid = new Guid(data.Slice(i, 16));
                    if (_guids.TryRemove(guid,out _))
                    {
                        if (s_guids.TryRemove(guid, out var value))
                        {
                            if (value.Item1 != this)
                            {
                                if (value.Item1.TryMatch(guid, out var linker, out var console))
                                {
                                    SendMessageList.CurrentThreadShare_Init(2+1+16);
                                    var buffer =SendMessageList.CurrentThreadShare_AddMessage(1 + 16);
                                    buffer[0] = 1;
                                    
                                    guid.TryWriteBytes(buffer[1..]);
                                    value.Item2.SendMessages(SendMessageList.CurrentThreadShare_ToByte());
                                    console.Value.SendMessages(SendMessageList.CurrentThreadShare_ToByte());
                                }
                            }
                        }
                    }
                }
                ReturnEmpty();
            }

           

            protected override void OnConnected()
            {
                Socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                Return();
            }
            protected override void OnDisconnected()
            {
                foreach (var i in _guids)
                {
                    if (s_guids.TryRemove(i.Key, out var value))
                    {
                        if (value.Item1 != this)
                        {
                            if (value.Item1.TryMatch(i.Key, out var linker, out var console))
                            {
                                SendMessageList.CurrentThreadShare_Init(2 + 1 + 16);
                                var buffer = SendMessageList.CurrentThreadShare_AddMessage(1 + 16);
                     
                                buffer[0] = 1;

                                i.Key.TryWriteBytes(buffer[1..]);
                                value.Item2.SendMessages(SendMessageList.CurrentThreadShare_ToByte());
                                console.Value.SendMessages(SendMessageList.CurrentThreadShare_ToByte());
                            }
                        }
                    }
                }
                base.OnDisconnected();
                TCPListener<P2PSLinker>.Return(this);
            }
            protected override void Reset()
            {
                _console = default;
                _guids.Clear();
                base.Reset();
            }
            protected override void OnReceiveMessage(ReceivedMessage receivedMessage)
            {
                switch (receivedMessage.Raw[0])
                {
                    case 1:
                        {
                            if (receivedMessage.Raw.Length != (1 + 16))
                            {
                                Close();
                                return;
                            }
                            if (_guids.Count > 2056)
                            {
                                Close();
                                return;
                            }
                            if (TryMatch(new Guid(receivedMessage.Raw[1..]), out var linker, out var console))
                            {
                                SendBuffer_Init(2 + 1 + 16);
                                var buffer = SendBuffer_AddMessageSpan(1 + 16);
                                buffer[0] = 1;
                                receivedMessage.Raw[1..].CopyTo(buffer[1..]);
                                SendMessageList.CurrentThreadShare_Init(2 + 1 + 16);
                                var otherBuffer = SendMessageList.CurrentThreadShare_AddMessage(1 + 16);
                                otherBuffer[0] = 1;
                                receivedMessage.Raw[1..].CopyTo(otherBuffer[1..]);
                                ReturnSendBuffer(console.Value, SendMessageList.CurrentThreadShare_ToByte());
                            }
                            else ReturnEmpty();
                            break;
                        }
                    case 2:
                        {
                            if ((receivedMessage.Raw.Length-1) % 16 != 0)
                            {
                                Close();
                                return;
                            }
                            Guids_Remove_2(receivedMessage.Raw[1..]);
                            break;
                        }
                    default:
                        {
                           
                            Close();
                            return;
                        }
                }
            }

            protected override void OnSafe(SafeMessageConsole console)
            {
                _console = console;
            }
        }


        sealed class P2PSLink : TCPSAEA.SafeMessageSAEA<P2PSLink>
        {
            SafeMessageConsole _console;
            Guid _guid;
            


            protected override void OnConnected()
            {
                Socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                Return();
            }

            protected override void OnReceiveMessage(ReceivedMessage receivedMessage)
            {
                if (_guid!=Guid.Empty||receivedMessage.Raw.Length!=16)
                {
                    Close();
                    return;
                }
                Guid guid = new(receivedMessage.Raw);
                if (guid == Guid.Empty)
                {
                    Close();
                    return;
                }
                while (true)
                {
                    if (s_readyGuids.TryAdd(guid, _console))
                    {
                        _guid = guid;
                        ReturnEmpty();
                        return;
                    }
                    else
                    {
                        if (s_readyGuids.TryRemove(guid, out var console))
                        {
                            Span<byte> tem_buffer = stackalloc byte[32];

                            IPEndPoint? endPoint = null;
                            try
                            {
                                endPoint = (IPEndPoint?)Socket.RemoteEndPoint;
                            }
                            catch (Exception) { }
                            if (endPoint is null)
                            {//=======================================
                                while (!s_readyGuids.TryAdd(guid, console))
                                {
                                    if (s_readyGuids.TryRemove(guid, out var temconsole))
                                    {
                                        IPEndPoint? temEndPoint = null;
                                        try
                                        {
                                            temEndPoint = (IPEndPoint?)temconsole.Self.Socket.RemoteEndPoint;
                                        }
                                        catch (Exception) { }
                                        if (temEndPoint is null)
                                        {
                                            temconsole.Self.Socket.Close();
                                            continue;
                                        }
                                        else
                                        {
                                            IPEndPoint? selfEndPoint = null;
                                            try
                                            {
                                                selfEndPoint = (IPEndPoint?)console.Self.Socket.RemoteEndPoint;
                                            }
                                            catch (Exception) { }
                                            if (selfEndPoint is null)
                                            {
                                                console = temconsole;
                                                continue;
                                            }




                                            tem_buffer[2] = 0;
                                            int count = temEndPoint.ToBytes(tem_buffer[3..]);
                                            Unsafe.WriteUnaligned(ref tem_buffer[0], (short)(1 + count));

                                            console.SendMessages(tem_buffer[..(3 + count)]);



                                            tem_buffer[2] = 1;
                                            count = selfEndPoint.ToBytes(tem_buffer[3..]);
                                            Unsafe.WriteUnaligned(ref tem_buffer[0], (short)(1 + count));
                                            temconsole.SendMessages(tem_buffer[..(3 + count)]);
                                            break;
                                        }
                                    }
                                    else
                                    {
                                        continue;
                                    }
                                }
                                //========================================
                                _guid = Guid.Empty;
                                Close();
                                return;
                            }




                            tem_buffer[2] = 0;
                            int tem_count = endPoint.ToBytes(tem_buffer[3..]);
                            Unsafe.WriteUnaligned(ref tem_buffer[0], (short)(1 + tem_count));




                            IPEndPoint? otherEndPoint = null;
                            try
                            {
                                otherEndPoint = (IPEndPoint?)console.Self.Socket.RemoteEndPoint;
                            }
                            catch (Exception) { }
                            if (otherEndPoint is null)
                            {
                                continue;
                            }
                            Span<byte> tem_Buffer1 = stackalloc byte[32];
                            int a_count = otherEndPoint.ToBytes(tem_Buffer1);
                            SendBuffer_Init(2 + 1 + a_count);
                            var buffer = SendBuffer_AddMessageSpan(1 + a_count);
                            buffer[0] = 1;
                            tem_Buffer1[..a_count].CopyTo(buffer[1..]);

                            _guid = Guid.Empty;
                            OverSendBuffer(console, tem_buffer[..(3 + tem_count)]);
                            return;
                        }
                        else
                        {
                            continue;
                        }
                    }
                }
            }
            protected override void OnDisconnected()
            {
                if (_guid != Guid.Empty)
                {
                    s_readyGuids.TryRemove(_guid, out _);

                }

                base.OnDisconnected();
                TCPListener<P2PSLink>.Return(this);
            }
            protected override void Reset()
            {
                _console = default;
                _guid = Guid.Empty;
                base.Reset();
            }

            protected override void OnSafe(SafeMessageConsole console)
            {
                _console= console;
            }
        }
    }
}
