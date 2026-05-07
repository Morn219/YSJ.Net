using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace YSJ.Net.P2P
{
    /// <summary>
    /// 
    /// </summary>
    /// <param name="header">建议长度不要超过472字节</param>
    /// <param name="Port"></param>
    public sealed class P2PLANLinker(ReadOnlyMemory<byte> header,ushort Port):IDisposable
    {
        public const int SuggestPort = 21952;
        public static ReadOnlyMemory<byte> SuggestHeader = UTF8Encoding.UTF8.GetBytes("ysjaljgybz");
        record DictionaryValue(TaskCompletionSource<Socket> Source,byte[] Id);

        readonly UdpClient _udpListener = new(Port);
        readonly Socket _tcplistener = new(AddressFamily.InterNetwork,SocketType.Stream, ProtocolType.Tcp);
        UdpClient? _udpSender;
        public event Action? Closed;
        readonly ConcurrentDictionary<Guid, DictionaryValue> _tasks = [];
        volatile int _isDisposed;
        public bool IsDisposed => _isDisposed == 1;
        readonly Guid _guid = Guid.CreateVersion7();
        ushort _Listenport;
    
        public void Init()
        {
            if (_udpSender is not null) return;

            StartListen();
            StartReceive();
            StartSend();
        }
        async void StartListen()
        {

            _Listenport = Port;

            while (true)
            {
                _Listenport++;
                if (_Listenport < 1024) _Listenport = 1024;
                try
                {
                    _tcplistener.Bind(new IPEndPoint(IPAddress.Any, _Listenport));
                }
                catch (Exception)
                {
                    continue;
                }
                break;
            }
            _tcplistener.Listen(21);

            while (true)
            {
                Socket socket;
                try
                {
                    socket = await _tcplistener.AcceptAsync();
                }
                catch (Exception)
                {
                    Dispose();
                    return;
                }
                StartVerify(socket);

            }

        }
        async void StartVerify(Socket socket)
        {

            

            using var owner = MemoryPool<byte>.Shared.Rent(2 + ushort.MaxValue);

            try
            {
                int counter = 0;
                while (true)
                {
                    counter += await socket.ReceiveAsync(owner.Memory);
                    if (counter >= 2)
                    {
                        break;
                    }

                }

                int length = BinaryPrimitives.ReadUInt16LittleEndian(owner.Memory.Span);
                if (length == 0)
                {
                    socket.Dispose();
                    return;
                }
                while (counter < length + 2)
                {
                    counter += await socket.ReceiveAsync(owner.Memory[counter..]);
                }
                if (counter != length + 2)
                {
                    socket.Dispose();
                    return;
                }
                if (!_tasks.TryRemove(new Guid(MD5.HashData(owner.Memory.Span.Slice(2, length))), out var _value))
                {
                    socket.Dispose();
                    return;
                }
                if (!_value.Id.SequenceEqual(owner.Memory.Span[..(length+2)]))
                {
                    _value.Source.SetException(new ArgumentException("md5(id)在此局域网存在重复情况"));
                    socket.Dispose();
                    return;
                }
                try
                {
                    await socket.SendAsync(owner.Memory[..(2 + length)]);
                }
                catch (Exception e)
                {
                    _value.Source.SetException(e);
                    socket.Dispose();
                    return;
                }
                _value.Source.SetResult(socket);
            }
            catch (Exception)
            {
                socket.Dispose();
                return;
            }
        }
        async void StartReceive()
        {
            while (true)
            {
                UdpReceiveResult result;
                int length = header.Length + 2 + 16 + 16;

                try
                {
                    result = await _udpListener.ReceiveAsync();
                }
                catch (Exception)
                {
                    Dispose();
                    return;
                }
                if (result.RemoteEndPoint.Address.AddressFamily!=AddressFamily.InterNetwork) continue;



                if (result.Buffer.Length != length) continue;

                if (!header.Span.SequenceEqual(result.Buffer.AsSpan()[..header.Length])) continue;
                var port = BinaryPrimitives.ReadUInt16LittleEndian(result.Buffer.AsSpan(header.Length, 2));
                if (port < 1024) continue;

                var remote_guid = new Guid(result.Buffer.AsSpan(length - 32, 16));
                if (remote_guid >= _guid) continue;


                var id_guid = new Guid(result.Buffer.AsSpan(length - 16, 16));

                if (!_tasks.TryRemove(id_guid, out var _value)) continue;

                StartRequest(new IPEndPoint(result.RemoteEndPoint.Address, port), _value);
               
            }
        }
        async static void StartRequest(IPEndPoint endPoint,DictionaryValue _value)
        {
            var tem_socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            byte[] buffer = new byte[_value.Id.Length];
            try
            {
                await tem_socket.ConnectAsync(endPoint);

                await tem_socket.SendAsync(_value.Id);
                
                int counter = 0;
                while (counter < _value.Id.Length)
                {
                    counter += await tem_socket.ReceiveAsync(buffer.AsMemory(counter..));
                }

            }
            catch (Exception e)
            {
                tem_socket.Dispose();
                _value.Source.SetException(e);
                return;
            }
            if (!buffer.SequenceEqual(_value.Id))
            {
                tem_socket.Dispose();
                _value.Source.SetException(new ArgumentException("md5(id)在此局域网存在重复情况"));
                return;
            }
            _value.Source.SetResult(tem_socket);
        }
        async void StartSend()
        {
            _udpSender = new()
            {
                EnableBroadcast = true
            };
            IPEndPoint broadcastEP = new(IPAddress.Broadcast, Port);
            byte[] sendData = new byte[header.Length + 2 + 16 + 16];
            header.CopyTo(sendData);
            BinaryPrimitives.WriteUInt16LittleEndian(sendData.AsSpan(header.Length, 2), _Listenport);
            _guid.TryWriteBytes(sendData.AsSpan(header.Length + 2, 16));
            int index = header.Length + 2 + 16;
            StartReceive();
            while (true)
            {

                foreach (var i in _tasks)
                {
                    i.Key.TryWriteBytes(sendData.AsSpan(index));
                    try
                    {
                        await _udpSender.SendAsync(sendData, sendData.Length, broadcastEP);
                    }
                    catch (Exception)
                    {
                        Dispose();
                        return;
                    }
                }
                await Task.Delay(3000);
            }
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="id">id.length <=65535</param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public Task<Socket> LinkAsync(ReadOnlySpan<byte>id,CancellationToken cancellationToken=default)
        {
            
            ArgumentOutOfRangeException.ThrowIfGreaterThan(id.Length, ushort.MaxValue,nameof(id.Length));
            if(id.Length==0)throw new ArgumentNullException(nameof(id));
            var taskSource = new TaskCompletionSource<Socket>();
       
            var guid = new Guid(MD5.HashData(id));
            byte[] buffer = new byte[id.Length + 2];
            id.CopyTo(buffer.AsSpan(2));
            BinaryPrimitives.WriteUInt16LittleEndian(buffer, (ushort)(buffer.Length-2));
            lock (_tasks)
            {
                if (_isDisposed==1)
                {
                    taskSource.SetCanceled(CancellationToken.None);
                    return taskSource.Task;
                }
                if (!_tasks.TryAdd(guid, new(taskSource, buffer)))
                {
                    ArgumentOutOfRangeException.ThrowIfEqual(guid, guid, "MD5(Id)");
                }
            }
            if (cancellationToken != default)
            {
                cancellationToken.Register(() =>
                {
                    if (_tasks.TryRemove(guid, out var _value))
                    {
                        _value.Source.TrySetCanceled();
                    }
                });
            }
            return taskSource.Task;
        }

        public void Dispose()
        {
            lock (_tasks)
            {
                if(_isDisposed==1) return;
                _isDisposed = 1;
                foreach (var i in _tasks) i.Value.Source.SetCanceled();
            }
            _udpListener.Dispose();
            _tcplistener.Dispose();
            _udpSender?.Dispose();
            Closed?.Invoke();
        }



    }
}
