using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;

namespace YSJ.Net
{
    /// <summary>
    /// 可复用的链接处理类
    /// </summary>
    public  abstract partial class TCPSAEA : SocketAsyncEventArgs 
    {
        public readonly struct SendBuffer(int length)
        {
            internal readonly byte[] _buffer = ArrayPool<byte>.Shared.Rent(length);
            internal readonly int _length = length;
            public Span<byte> Raw => new(_buffer, 0, _length);
            public void Dispose()
            {
                ArrayPool<byte>.Shared.Return(_buffer);
            }
        }
        /// <summary>
        /// 指示发送完数据后的操作
        /// </summary>
        enum HowAfterSend
        { 
            receive,
            yield, 
            over,
            undefined
        }

        const int MAXDEPTH = (1+9+9+9+2+1+9+1+9+9+9+5+2+9);
        internal static Socket NewSocket()
        {
            return new Socket(SocketType.Stream, ProtocolType.Tcp)
            {
                LingerState = new LingerOption(true, 0)
            };
        }

        int _currentDepth = 0;
        HowAfterSend _howAfterSend;
        bool _socketIsOther;
        protected int YieldOffset { get; private set; }
 protected int YieldLength { get; private set; }
        int _receivedLength;
        bool _isSendBuffer;

#pragma warning disable CS8603 // 可能返回 null 引用。
        /// <summary>
        /// 获取底层socket，socket存储在UserToken中
        /// </summary>
        public Socket Socket=>Unsafe.As<Socket>(UserToken);
#pragma warning restore CS8603 // 可能返回 null 引用。


        /// <summary>
        /// 接收缓冲区，默认固定分配，缓冲区大小严格为init初始化的buffersize
        /// </summary>
        [NotNull]
        public  byte[]? ReceiveBuffer { get; internal set; }





        protected sealed override void OnCompleted(SocketAsyncEventArgs e)
        {

            switch (e.LastOperation)
            {
                case SocketAsyncOperation.Receive:
                    _currentDepth = 0;
                    ProcessReceive();
                    break;
                case SocketAsyncOperation.Send:
#pragma warning disable CS8604 // 引用类型参数可能为 null。
                    if (_isSendBuffer) ArrayPool<byte>.Shared.Return(Buffer);
#pragma warning restore CS8604 // 引用类型参数可能为 null。
                    if (SocketError == SocketError.Success|| _socketIsOther)
                    {
                        _currentDepth = 0;
                        switch (_howAfterSend)
                        {
                            case HowAfterSend.receive:Return();break;
                            case HowAfterSend.yield:
                                {
                                    InvokeOnReceived();
                                    break;
                                }
                            case HowAfterSend.undefined:InvokeOnUndefine();break;
                            case HowAfterSend.over:Over();break;
                            default: throw new ArgumentException($"RawSAEA  send后遇到非HowAfterSend事件，事件值：{_howAfterSend}");
                        }
                    }
                    else 
                    {
                            if (SocketError == SocketError.OperationAborted)
                            {
                                UserToken = default;
                                OnDisconnected();
                            }
                            else Disconnect();
                    }
                    break;
               
                case SocketAsyncOperation.Disconnect:
                    ProcessDisconnect();
                    break;

                default:
                    throw new ArgumentException($"RawSAEA 遇到非接收，发送，关闭 事件，类型：{e.LastOperation}");
            }
        }

        void ProcessReceive()
        {
            if (BytesTransferred > 0 && SocketError == SocketError.Success)
            {
      
                if (_receivedLength != 0)
                {
                    YieldLength = BytesTransferred + _receivedLength;
                    _receivedLength = 0;
                }
                else YieldLength = BytesTransferred;
                YieldOffset = 0;
                InvokeOnReceived();

            }
            else
            {

                if (SocketError == SocketError.Success)
                {
                    try
                    {
                        Socket.Shutdown(SocketShutdown.Both);
                        Conditional.PrintDebug ($"已接受对端fin，shutdown成功关闭");
                    }
                    catch (Exception e)
                    {
                        Conditional.PrintWarning($"已接受对端fin，但shutdown失败：{e}");
                    }

                }
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                    return;
                }
                else
                {
                    Conditional.PrintWarning($"接收数据异常：{SocketError}");
                }
                Disconnect();
            }
        }



        void ProcessDisconnect()
        {
            if (SocketError == SocketError.Success)
            {
                Conditional.PrintDebug($"Disconnect异步重用成功");
                OnDisconnected();
            }
            else if (SocketError == SocketError.OperationAborted)
            {
                Conditional.PrintWarning($"Disconnect异步重用失败：Socket已释放，SocketError:{SocketError}");
                UserToken = default;
                OnDisconnected();
            }
            else
            {
                Conditional.PrintWarning($"Disconnect异步重用失败：{SocketError}");
                Socket.Close();
                UserToken = default;
                OnDisconnected();
            }
        }

        private void Disconnect()
        {
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.DisconnectAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"Disconnect重用异常，将直接Close：异常：{e}");
                Socket.Close();
                UserToken = default;
                OnDisconnected();
                return;
            }
            if (!willRaiseEvent)
            {
                ProcessDisconnect();
            }
        }
        protected void Return(Socket other ,int offset,int length)
        {
            SetBuffer(ReceiveBuffer,offset,length);
            _howAfterSend = HowAfterSend.receive;
            _socketIsOther = true;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                Return();
                return;
            }
            if (!willRaiseEvent)
            {
                Return();
            }
        }
        protected void Return(int offset, int length)
        {
            SetBuffer(ReceiveBuffer,offset,length);
            _howAfterSend = HowAfterSend.receive;
            _socketIsOther = false;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                if (SocketError == SocketError.Success) Return();
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void Return(Memory<byte> response)
        {
            SetBuffer(response);
            _howAfterSend = HowAfterSend.receive;
            _socketIsOther = false;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                if (SocketError == SocketError.Success) Return();
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void Return(SendBuffer sendBuffer)
        {
            
            SetBuffer(sendBuffer._buffer,0,sendBuffer._length);
            _howAfterSend = HowAfterSend.receive;
            _socketIsOther = false;
            _isSendBuffer = true;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                sendBuffer.Dispose();
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                sendBuffer.Dispose();
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                sendBuffer.Dispose();
                if (SocketError == SocketError.Success)
                {
                    Return();
                }
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        /// <summary>
        /// 接收数据不全，暂不处理，需要再次接收，请调用此方法
        /// </summary>
        /// <param name="offset">已接收的数据起始位置</param>
        /// <param name="receivedLength">已接收的数据长度</param>
        protected void Continue(int offset,int receivedLength)
        {
            if(offset!=0) new Span<byte>(ReceiveBuffer, offset, receivedLength).CopyTo(ReceiveBuffer);
            _receivedLength = receivedLength;
            SetBuffer(ReceiveBuffer, receivedLength, ReceiveBuffer.Length-receivedLength);
            bool willRaiseEvent = false;
            try
            {
                willRaiseEvent = Socket.ReceiveAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"send发送成功，但重启reveive异常：{e}");
                Disconnect();
            }
            if (!willRaiseEvent)
            {
                ProcessReceive();
            }

        }

        internal protected void Return()
        {
            SetBuffer(ReceiveBuffer,0,ReceiveBuffer.Length);
            bool willRaiseEvent = false;
            try
            {
                willRaiseEvent = Socket.ReceiveAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"send发送成功，但重启reveive异常：{e}");
                Disconnect();
            }
            if (!willRaiseEvent)
            {
                ProcessReceive();
            }
        }
        protected void UndefineReturn(int offset,int length)
        {
            SetBuffer(ReceiveBuffer,offset,length);
            _howAfterSend = HowAfterSend.undefined;
            _socketIsOther = false;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                if (SocketError == SocketError.Success) InvokeOnUndefine();
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void UndefineReturn( Memory<byte> response)
        {
            SetBuffer(response);
            _howAfterSend = HowAfterSend.undefined;
            _socketIsOther = false;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                if (SocketError == SocketError.Success) InvokeOnUndefine();
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void UndefineReturn(SendBuffer sendBuffer)
        {
            SetBuffer(sendBuffer._buffer, 0, sendBuffer._length);
            _howAfterSend = HowAfterSend.undefined;
            _socketIsOther =false;
            _isSendBuffer =true;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                sendBuffer.Dispose();
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                sendBuffer.Dispose();
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                sendBuffer.Dispose();
                if (SocketError == SocketError.Success) InvokeOnUndefine();
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void UndefineReturn(Socket other, int offset, int length)
        {
            SetBuffer(ReceiveBuffer,offset,length);
            _howAfterSend = HowAfterSend.undefined;
            _socketIsOther = true;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                InvokeOnUndefine();
                return;
            }
            if (!willRaiseEvent)
            {
                InvokeOnUndefine();
            }
        }
        protected void UndefineReturn(Socket other, Memory<byte> response)
        {
            SetBuffer(response);
            _howAfterSend = HowAfterSend.undefined;
            _socketIsOther = true;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                InvokeOnUndefine();
                return;
            }
            if (!willRaiseEvent)
            {
                InvokeOnUndefine();
            }
        }
        protected void UndefineReturn(Socket other,SendBuffer sendBuffer)
        {
            SetBuffer(sendBuffer._buffer, 0, sendBuffer._length);
            _howAfterSend = HowAfterSend.undefined;
            _socketIsOther = true;
            _isSendBuffer =true;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                sendBuffer.Dispose();
                InvokeOnUndefine();
                return;
            }
            if (!willRaiseEvent)
            {
                sendBuffer.Dispose();
                InvokeOnUndefine();
            }
        }
        protected void YieldReturn(int offset,int length,int yieldOffset, int yieldLength)
        {
            SetBuffer(ReceiveBuffer,offset,length);
            _howAfterSend = HowAfterSend.yield;
            _socketIsOther = false;
            YieldOffset = yieldOffset;
            YieldLength = yieldLength;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                if (SocketError == SocketError.Success) InvokeOnReceived();
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void YieldReturn(Memory<byte>response, int yieldOffset, int yieldLength)
        {
            SetBuffer(response);
            _howAfterSend = HowAfterSend.yield;
            _socketIsOther = false;
            YieldOffset = yieldOffset;
            YieldLength = yieldLength;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                if (SocketError == SocketError.Success) InvokeOnReceived();
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void YieldReturn(SendBuffer sendBuffer, int yieldOffset, int yieldLength)
        {
            SetBuffer(sendBuffer._buffer, 0, sendBuffer._length);
            _howAfterSend = HowAfterSend.yield;
            _socketIsOther = false;
            YieldOffset = yieldOffset;
            YieldLength = yieldLength;
            _isSendBuffer =true;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                sendBuffer.Dispose();
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                sendBuffer.Dispose();
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                sendBuffer.Dispose();
                if (SocketError == SocketError.Success) InvokeOnReceived();
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void YieldReturn(Socket other , int offset, int length, int yieldOffset, int yieldLength)
        {
            SetBuffer(ReceiveBuffer,offset,length);
            _howAfterSend = HowAfterSend.yield;
            _socketIsOther = true;
            YieldOffset = yieldOffset;
            YieldLength = yieldLength;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                InvokeOnReceived();
                return;
            }
            if (!willRaiseEvent)
            {
                InvokeOnReceived();
            }
        }
        protected void YieldReturn(Socket other, Memory<byte>response, int yieldOffset, int yieldLength)
        {
            SetBuffer(response);
            _howAfterSend = HowAfterSend.yield;
            _socketIsOther = true;
            YieldOffset = yieldOffset;
            YieldLength = yieldLength;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                InvokeOnReceived();
                return;
            }
            if (!willRaiseEvent)
            {
                InvokeOnReceived();
            }
        }
        protected void YieldReturn(Socket other, SendBuffer sendBuffer, int yieldOffset, int yieldLength)
        {
            SetBuffer(sendBuffer._buffer, 0, sendBuffer._length);
            _howAfterSend = HowAfterSend.yield;
            _socketIsOther = true;
            YieldOffset = yieldOffset;
            YieldLength = yieldLength;
            _isSendBuffer = true;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                sendBuffer.Dispose();
                InvokeOnReceived();
                return;
            }
            if (!willRaiseEvent)
            {
                sendBuffer.Dispose();
                InvokeOnReceived();
            }
        }
        protected void Over(int offset,int length)
        {
            SetBuffer(ReceiveBuffer,offset,length);
            _howAfterSend = HowAfterSend.over;
            _socketIsOther = false;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                if (SocketError == SocketError.Success)
                {
                    Over();
                }
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void Over(Memory<byte>response)
        {
            SetBuffer(response);
            _howAfterSend = HowAfterSend.over;
            _socketIsOther = false;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                if (SocketError == SocketError.Success)
                {
                    Over();
                }
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        protected void Over(SendBuffer sendBuffer)
        {
            SetBuffer(sendBuffer._buffer, 0, sendBuffer._length);
            _howAfterSend = HowAfterSend.over;
            _socketIsOther = false;
            _isSendBuffer =true;

            bool willRaiseEvent;
            try
            {
                willRaiseEvent = Socket.SendAsync(this);
            }
            catch (ObjectDisposedException)
            {
                sendBuffer.Dispose();
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                sendBuffer.Dispose();
                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                Disconnect();
                return;
            }
            if (!willRaiseEvent)
            {
                sendBuffer.Dispose();
                if (SocketError == SocketError.Success)
                {
                    Over();
                }
                else if (SocketError == SocketError.OperationAborted)
                {
                    UserToken = default;
                    OnDisconnected();
                }
                else Disconnect();
            }
        }
        /// <summary>
        /// 此方法会向对端发送关闭信号，代表本端不再发送数据，但仍可以接受处理数据，此后onreceived事件中不能再发送数据，否则会有异常，如何避免异常需要子类实现（可以通过IsOver获取当前链接状态）
        /// </summary>
        /// <param name="other"></param>
        /// <param name="response"></param>
        protected void Over(Socket other, int offset, int length)
        {
            SetBuffer(ReceiveBuffer,offset,length);
            _howAfterSend = HowAfterSend.over;
            _socketIsOther = true;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                Over();
                return;
            }
            if (!willRaiseEvent)
            {
                Over();
            }
        }
        protected void Over(Socket other, Memory<byte>response)
        {
            SetBuffer(response);
            _howAfterSend = HowAfterSend.over;
            _socketIsOther = true;
            _isSendBuffer = false;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                Over();
                return;
            }
            if (!willRaiseEvent)
            {
                Over();
            }
        }
        protected void Over(Socket other, SendBuffer sendBuffer)
        {
            SetBuffer(sendBuffer._buffer, 0, sendBuffer._length);
            _howAfterSend = HowAfterSend.over;
            _socketIsOther = true;
            _isSendBuffer = true;
            bool willRaiseEvent;
            try
            {
                willRaiseEvent = other.SendAsync(this);
            }
            catch (Exception)
            {
                sendBuffer.Dispose();
                Over();
                return;
            }
            if (!willRaiseEvent)
            {
                sendBuffer.Dispose();
                Over();
            }
        }
        protected void Over()
        {
            try
            {
                Socket.Shutdown(SocketShutdown.Send);
            }
            catch (ObjectDisposedException)
            {
                UserToken = default;
                OnDisconnected();
                return;
            }
            catch (Exception e)
            {
                Conditional.PrintWarning($"主动关闭异常：{e}");
                Disconnect();
            }
            Return();
        }
        /// <summary>
        ///强制立即关闭底层链接，会触发关闭事件
        /// </summary>
        protected void Close()
        { 
            Socket.Close();
            UserToken = null;
           
            OnDisconnected();
        }
        /// <summary>
        /// 必须包含Return方法，才会开始接收远端数据
        /// </summary>
        internal protected abstract void OnConnected();
        void InvokeOnReceived()
        {
            if (_currentDepth++ > MAXDEPTH)
            {
                _currentDepth = 0;
                ThreadPool.QueueUserWorkItem(_ => OnReceived());
                Conditional.PrintWarning($"超出调用深度，OnReceived已转为异步执行");
            }
            else
            {
                OnReceived();
            }
        }
        void InvokeOnUndefine()
        {
            if (_currentDepth++ > MAXDEPTH)
            {
                _currentDepth = 0;
                ThreadPool.QueueUserWorkItem(_=>OnUndefine());
                Conditional.PrintWarning($"超出调用深度，OnUndefine已转为异步执行");
            }
            else
            {
                OnUndefine();
            }
        }
        /// <summary>
        /// 子类实现时，应去掉Base()
        /// </summary>
        /// <exception cref="NotImplementedException"></exception>
        protected virtual void OnUndefine()
        { 
            throw new NotImplementedException("Undefine方法还未实现，请勿调用UndefineReturn");
        }
        /// <summary>
        /// 接收事件，通过yieldoffset和yieldlength处理接收缓冲区数据，在此方法内可以使用Return,Continue，Over，Close来处理响应
        /// </summary>
        protected abstract void OnReceived();
        /// <summary>
        /// 必须在最后调用TCPListener<MySAEA>.Return(this);
        /// 关闭事件，主动和被动关闭都会触发（可释放非托管资源）,不要在此引用Socket，因为此时Socket可能为null，也有可能为新的实例
        /// </summary>
        protected abstract void OnDisconnected();
        /// <summary>
        /// 此类被设计为可复用，当前方法用于回收时数据重置
        /// </summary>
        protected internal virtual void Reset()
        {
            _currentDepth = 0;
            _receivedLength = 0;
            UserToken ??= NewSocket();
            SetBuffer(null, 0, 219);
        }
        /// <summary>
        /// 此类被设计为可复用，当前方法用于不可回收时 可复用的非托管资源释放
        /// </summary>
        public new virtual void Dispose()
        {
            if (UserToken is not null) Socket.Dispose();
            base.Dispose();
        }
    }


   
}
