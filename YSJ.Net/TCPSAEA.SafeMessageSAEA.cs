using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using static System.Runtime.InteropServices.JavaScript.JSType;
using static YSJ.Net.TCPSAEA;



namespace YSJ.Net
{
    /// <summary>
    /// 
    /// </summary>
    /// <param name="buffer">推荐使用stackalloc创建，避免栈溢出此类只适用于发送短消息</param>
    public ref struct StackSendMessageList(Span<byte>buffer)
    {
        int _index;
        readonly Span<byte> _raw = buffer;
        public Span<byte> AddMessage(int messageLength)
        {
            
            Unsafe.WriteUnaligned(ref _raw[_index], (short)messageLength);
            int index = _index + 2;
            _index = index + messageLength;

            return _raw.Slice(index,messageLength);
        }
        public readonly Span<byte> ToByte()
        {
            return _raw[.._index];
        }
    }

    public struct SendMessageList
    {
        [ThreadStatic]
        internal static byte[]? ts_raw;
        [ThreadStatic]
        internal static int ts_index;

        /// <summary>
        /// 每条消息带有2字节的消息头，如添加一条16字节的消息，则会消耗缓冲区18字节的空间
        /// </summary>
        /// <param name="length">length要大于等于（总的消息长度）</param>
        public static void CurrentThreadShare_Init(int length)
        {
            ts_index = 0;
            if (ts_raw is null) ts_raw = ArrayPool<byte>.Shared.Rent(length);
            else
            {
                if (ts_raw.Length < length)
                {
                    ArrayPool<byte>.Shared.Return(ts_raw);
                    ts_raw = ArrayPool<byte>.Shared.Rent(length);
                }
            }
        }

        public static Span<byte> CurrentThreadShare_AddMessage(int messageLength)
        {
#pragma warning disable CS8602 // 解引用可能出现空引用。
            Unsafe.WriteUnaligned(ref ts_raw[ts_index], (short)messageLength);
#pragma warning restore CS8602 // 解引用可能出现空引用。
            ts_index += (2 + messageLength);

            return new Span<byte>(ts_raw, ts_index - messageLength, messageLength);
        }
    
        public static Span<byte> CurrentThreadShare_ToByte()
        {
            return new Span<byte>(ts_raw, 0, ts_index);
        }

        readonly byte[] _raw;
        int _index;

        internal SendMessageList(byte[] raw, int length)
        {
            _raw = raw;
            _index = length;
        }

        public SendMessageList(int length)
        {
            _raw = ArrayPool<byte>.Shared.Rent(length);
        }

        /// <summary>
        /// 上层框架会自动调用此方法，除非消息构建失败，可以手动调用
        /// </summary>
        public readonly void Dispose()
        {
            ArrayPool<byte>.Shared.Return(_raw);
        }
        public Memory<byte> AddMessage(int messageLength)
        {
            Unsafe.WriteUnaligned(ref _raw[_index], (short)messageLength);
            int index = _index + 2;
            _index += (messageLength + 2);
            return new Memory<byte>(_raw, index, messageLength);
        }
        internal readonly Span<byte> GetMessage()
        {
            return new Span<byte>(_raw, 0, _index);
        }
    }



    public partial class TCPSAEA
    {
        static class StaticSafeMessageSAEA
        {
            public static readonly byte s_value_LoginSuccess = (byte)(BitConverter.IsLittleEndian ? 0b00000011 : 0b00000010);
          

            [ThreadStatic]
            public static byte[]? ts_buffer_key;
            /// <summary>
            /// 一次只承载一个消息
            /// </summary>
            [ThreadStatic]
            public static byte[]? ts_receiveBuffer;
            [ThreadStatic]
            public static byte[]? ts_sendBuffer;



        }



        /// <summary>
        /// 注：缓冲区长度至少大于等于272，此类只对接收到的消息进行安全性检查，对主动发送的消息不进行检查，需要下层确保发送的单条消息或者多条消息的长度总和+18 ，要小于等于设置的缓冲区大小
        /// </summary>
        /// <typeparam name="T">因SafeSAEA 密钥管理部分使用静态字段，所以需要添加泛型针对不同子类生成专属的静态字段</typeparam>
        public abstract partial class SafeMessageSAEA<T> : TCPSAEA where T : TCPSAEA, new()
        {
            internal enum UndefineState
            {
                Continue,
                ContinueYieldData,
                ReturnSendBuffer,
                UndefineAfterOtherSend,
                SendAndReturnSendBuffer,
                NextReceivedMessage,
                Disconnect,
                OverSendBuffer,
                OverEmpty,
                DisposeSendBufferAndNextReceivedMessage,
                DisposeSendBufferAndOverEmpty,
            }
            enum MSGState
            {
                Single,
                Muliti,
            }
            readonly struct MSG(byte[] raw, MSGState state, int length)
            {
                public readonly byte[] Raw = raw;
                public readonly MSGState State = state;
                public readonly int Length = length;
            }

            public readonly struct SafeMessageConsole
            {
                readonly int _flag;
                public readonly SafeMessageSAEA<T> Self { get; }
                internal SafeMessageConsole(int flag, SafeMessageSAEA<T> self)
                {
                    _flag = flag;
                    Self = self;
                }
                public readonly void SendMessages(Span<byte> messages)
                {
                    Span<byte> nonce = stackalloc byte[12];
                    Span<byte> data;
                    int length, lengthFlag;
                    if (Unsafe.ReadUnaligned<short>(ref messages[0]) == messages.Length - 2)
                    {
                        data = messages[2..];
                        lengthFlag = messages.Length - 2;
                        length = lengthFlag;
                    }
                    else
                    {
                        data = messages;
                        lengthFlag = -messages.Length;
                        length = messages.Length;
                    }
                    Self._sendLock.Enter();
                    if (Self._sendIndex == 0)
                    {
                        if (_flag != Self._flag)
                        {
                            Self._sendLock.Exit();
                            return;
                        }
                        SendBuffer buffer = new(length + 18);
                        var self = Self._self;
                        try
                        {
                            self.Increment(nonce);
                            Self._gcm!.Encrypt(nonce, data, buffer.Raw[18..], buffer.Raw[2..18]);
                            Unsafe.WriteUnaligned(ref buffer.Raw[0], (short)lengthFlag);
                        }
                        catch (Exception)
                        {
                            Self._sendLock.Exit();
                            buffer.Dispose();
                            return;
                        }
                        Self._self = self;
                        var s = Get();
                        s.SetBuffer(buffer._buffer, 0, buffer._length);
                        bool a;
                        try
                        {
                            a = Self.Socket.SendAsync(s);
                        }
                        catch (Exception)
                        {
                            Self._sendLock.Exit();
                            Return(s);
                            buffer.Dispose();
                            return;
                        }
                        Self._sendLock.Exit();
                        if (!a)
                        {

                            Return(s);
                            buffer.Dispose();
                        }

                        return;
                    }
                    else
                    {
                        if (Self._sendIndex + (18 + length) <= Self.ReceiveBuffer.Length)
                        {

                            while (Self.YieldLength > 0 && Self.YieldOffset < Self._sendIndex + 18 + length)
                            {
                                if (Self.YieldLength > 18)
                                {
                                    int r_lengthFlag = Unsafe.ReadUnaligned<short>(ref Self.ReceiveBuffer[Self.YieldOffset]);
                                    int r_length = r_lengthFlag > 0 ? r_lengthFlag : -r_lengthFlag;
                                    if (r_length + 18 > Self.ReceiveBuffer.Length || r_length == 0)
                                    {
                                        Self._sendLock.Exit();
                                        return;
                                    }
                                    if (r_length + 18 > Self.YieldLength)
                                    {
                                        var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                        Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                        Self._yieldData = temBuffer;
                                        Self._yieldData_Length = Self.YieldLength;
                                        Self.YieldLength = 0;
                                        break;
                                    }
                                    var r_temBuffer = ArrayPool<byte>.Shared.Rent(r_length);
                                    try
                                    {
                                        Self._remote.Increment(nonce);

                                        Self._gcm!.Decrypt(nonce, Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 18, r_length), Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 2, 16), r_temBuffer.AsSpan(0, r_length));
                                    }
                                    catch (Exception)
                                    {
                                        Self._sendLock.Exit();
                                        ArrayPool<byte>.Shared.Return(r_temBuffer);
                                        return;
                                    }
                                    Self._receiveMSGs.Enqueue(new MSG(r_temBuffer, r_lengthFlag > 0 ? MSGState.Single : MSGState.Muliti, r_length));
                                    Self.YieldLength -= (r_length + 18);
                                    Self.YieldOffset += (r_length + 18);
                                    continue;
                                }
                                else
                                {
                                    var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                    Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                    Self._yieldData = temBuffer;
                                    Self._yieldData_Length = Self.YieldLength;
                                    Self.YieldLength = 0;
                                    break;
                                }
                            }


                            try
                            {
                                Self._self.Increment(nonce);
                                Self._gcm!.Encrypt(nonce, data, Self.ReceiveBuffer.AsSpan(Self._sendIndex + 18, length), Self.ReceiveBuffer.AsSpan(Self._sendIndex + 2, 16));
                                Unsafe.WriteUnaligned(ref Self.ReceiveBuffer[Self._sendIndex], (short)lengthFlag);
                                Self._sendIndex += (18 + length);
                            }
                            catch (Exception)
                            {
                                Self._sendLock.Exit();
                                return;
                            }
                            Self._sendLock.Exit();
                            return;
                        }
                        else
                        {
                            while (Self.YieldLength > 0)
                            {
                                if (Self.YieldLength > 18)
                                {
                                    int r_lengthFlag = Unsafe.ReadUnaligned<short>(ref Self.ReceiveBuffer[Self.YieldOffset]);
                                    int r_length = r_lengthFlag > 0 ? r_lengthFlag : -r_lengthFlag;
                                    if (r_length + 18 > Self.ReceiveBuffer.Length || r_length == 0)
                                    {
                                        Self._sendLock.Exit();
                                        return;
                                    }
                                    if (r_length + 18 > Self.YieldLength)
                                    {
                                        var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                        Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                        Self._yieldData = temBuffer;
                                        Self._yieldData_Length = Self.YieldLength;
                                        Self.YieldLength = 0;
                                        break;
                                    }
                                    var r_temBuffer = ArrayPool<byte>.Shared.Rent(r_length);
                                    try
                                    {
                                        Self._remote.Increment(nonce);

                                        Self._gcm!.Decrypt(nonce, Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 18, r_length),Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 2, 16) ,r_temBuffer.AsSpan(0, r_length));
                                    }
                                    catch (Exception)
                                    {
                                        Self._sendLock.Exit();
                                        ArrayPool<byte>.Shared.Return(r_temBuffer);
                                        return;
                                    }
                                    Self._receiveMSGs.Enqueue(new MSG(r_temBuffer, r_lengthFlag > 0 ? MSGState.Single : MSGState.Muliti, r_length));
                                    Self.YieldLength -= (r_length + 18);
                                    Self.YieldOffset += (r_length + 18);
                                    continue;
                                }
                                else
                                {
                                    var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                    Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                    Self._yieldData = temBuffer;
                                    Self._yieldData_Length = Self.YieldLength;
                                    Self.YieldLength = 0;
                                    break;
                                }
                            }
                            var s_buffer = Self.ReceiveBuffer;
                            Self.ReceiveBuffer = ArrayPool<byte>.Shared.Rent(TCPListener<T>.BufferSize);
                            int temIndex = Self._sendIndex;
                            Self._sendIndex = length;
                            try
                            {
                                Self._self.Increment(nonce);
                                Self._gcm!.Encrypt(nonce, data, Self.ReceiveBuffer.AsSpan(Self._sendIndex + 18, length), Self.ReceiveBuffer.AsSpan(Self._sendIndex + 2, 16));
                                Unsafe.WriteUnaligned(ref Self.ReceiveBuffer[Self._sendIndex], (short)lengthFlag);
                                Self._sendIndex += (18 + length);
                            }
                            catch (Exception)
                            {

                                ArrayPool<byte>.Shared.Return(Self.ReceiveBuffer);
                                Self.ReceiveBuffer = s_buffer;
                                Self._sendIndex = temIndex;
                                Self._sendLock.Exit();
                                return;
                            }
                            var s = Get();
                            s.SetBuffer(s_buffer, 0, temIndex);
                            bool a;
                            try
                            {
                                a = Self.Socket.SendAsync(s);
                            }
                            catch (Exception)
                            {
                                ArrayPool<byte>.Shared.Return(Self.ReceiveBuffer);
                                Self.ReceiveBuffer = s_buffer;
                                Self._sendIndex = temIndex;
                                Self._sendLock.Exit();
                                Return(s);
                                return;
                            }
                            Self._sendLock.Exit();
                            if (!a)
                            {

                                ArrayPool<byte>.Shared.Return(s_buffer);
                                Return(s);
                            }
                            return;

                        }
                    }
                }
                public readonly void SendMessages(SendMessageList sendMessageList)
                {
                    Span<byte> nonce = stackalloc byte[12];
                    Span<byte> data;
                    Span<byte> messages = sendMessageList.GetMessage();
                    int length, lengthFlag;
                    if (Unsafe.ReadUnaligned<short>(ref messages[0]) == messages.Length - 2)
                    {
                        data = messages[2..];
                        lengthFlag = messages.Length - 2;
                        length = lengthFlag;
                    }
                    else
                    {
                        data = messages;
                        lengthFlag = -messages.Length;
                        length = messages.Length;
                    }
                    Self._sendLock.Enter();
                    if (Self._sendIndex == 0)
                    {
                        if (_flag != Self._flag)
                        {
                            Self._sendLock.Exit();
                            sendMessageList.Dispose();
                            return;
                        }
                        SendBuffer buffer = new(length + 18);
                        var self = Self._self;
                        try
                        {
                            self.Increment(nonce);
                            Self._gcm!.Encrypt(nonce, data, buffer.Raw[18..], buffer.Raw[2..18]);
                            Unsafe.WriteUnaligned(ref buffer.Raw[0], (short)lengthFlag);
                        }
                        catch (Exception)
                        {
                            Self._sendLock.Exit();
                            buffer.Dispose();
                            sendMessageList.Dispose();
                            return;
                        }
                        sendMessageList.Dispose();
                        Self._self = self;
                        var s = Get();
                        s.SetBuffer(buffer._buffer, 0, buffer._length);
                        bool a;
                        try
                        {
                            a = Self.Socket.SendAsync(s);
                        }
                        catch (Exception)
                        {
                            Self._sendLock.Exit();
                            buffer.Dispose();
                            Return(s);
                            return;
                        }
                        Self._sendLock.Exit();
                        if (!a)
                        {

                            buffer.Dispose();
                            Return(s);
                        }

                        return;
                    }
                    else
                    {
                        if (Self._sendIndex + (18 + length) <= Self.ReceiveBuffer.Length)
                        {

                            while (Self.YieldLength > 0 && Self.YieldOffset < Self._sendIndex + 18 + length)
                            {
                                if (Self.YieldLength > 18)
                                {
                                    int r_lengthFlag = Unsafe.ReadUnaligned<short>(ref Self.ReceiveBuffer[Self.YieldOffset]);
                                    int r_length = r_lengthFlag > 0 ? r_lengthFlag : -r_lengthFlag;
                                    if (r_length + 18 > Self.ReceiveBuffer.Length || r_length == 0)
                                    {
                                        Self._sendLock.Exit();
                                        sendMessageList.Dispose();

                                        return;
                                    }
                                    if (r_length + 18 > Self.YieldLength)
                                    {
                                        var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                        Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                        Self._yieldData = temBuffer;
                                        Self._yieldData_Length = Self.YieldLength;
                                        Self.YieldLength = 0;
                                        break;
                                    }
                                    var r_temBuffer = ArrayPool<byte>.Shared.Rent(r_length);
                                    try
                                    {
                                        Self._remote.Increment(nonce);

                                        Self._gcm!.Decrypt(nonce, Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 18, r_length), Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 2, 16), r_temBuffer.AsSpan(0, r_length));
                                    }
                                    catch (Exception)
                                    {
                                        Self._sendLock.Exit();
                                        sendMessageList.Dispose();
                                        ArrayPool<byte>.Shared.Return(r_temBuffer);

                                        return;
                                    }
                                    Self._receiveMSGs.Enqueue(new MSG(r_temBuffer, r_lengthFlag > 0 ? MSGState.Single : MSGState.Muliti, r_length));
                                    Self.YieldLength -= (r_length + 18);
                                    Self.YieldOffset += (r_length + 18);
                                    continue;
                                }
                                else
                                {
                                    var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                    Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                    Self._yieldData = temBuffer;
                                    Self._yieldData_Length = Self.YieldLength;
                                    Self.YieldLength = 0;
                                    break;
                                }
                            }


                            try
                            {
                                Self._self.Increment(nonce);
                                Self._gcm!.Encrypt(nonce, data, Self.ReceiveBuffer.AsSpan(Self._sendIndex + 18, length), Self.ReceiveBuffer.AsSpan(Self._sendIndex + 2, 16));
                                Unsafe.WriteUnaligned(ref Self.ReceiveBuffer[Self._sendIndex], (short)lengthFlag);
                                Self._sendIndex += (18 + length);
                            }
                            catch (Exception)
                            {
                                Self._sendLock.Exit();

                                return;
                            }
                            Self._sendLock.Exit();

                            return;
                        }
                        else
                        {
                            while (Self.YieldLength > 0)
                            {
                                if (Self.YieldLength > 18)
                                {
                                    int r_lengthFlag = Unsafe.ReadUnaligned<short>(ref Self.ReceiveBuffer[Self.YieldOffset]);
                                    int r_length = r_lengthFlag > 0 ? r_lengthFlag : -r_lengthFlag;
                                    if (r_length + 18 > Self.ReceiveBuffer.Length || r_length == 0)
                                    {
                                        Self._sendLock.Exit();

                                        return;
                                    }
                                    if (r_length + 18 > Self.YieldLength)
                                    {
                                        var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                        Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                        Self._yieldData = temBuffer;
                                        Self._yieldData_Length = Self.YieldLength;
                                        Self.YieldLength = 0;
                                        break;
                                    }
                                    var r_temBuffer = ArrayPool<byte>.Shared.Rent(r_length);
                                    try
                                    {
                                        Self._remote.Increment(nonce);

                                        Self._gcm!.Decrypt(nonce, Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 18, r_length), Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 2, 16),r_temBuffer.AsSpan(0, r_length));
                                    }
                                    catch (Exception)
                                    {
                                        Self._sendLock.Exit();
                                        ArrayPool<byte>.Shared.Return(r_temBuffer);

                                        return;
                                    }
                                    Self._receiveMSGs.Enqueue(new MSG(r_temBuffer, r_lengthFlag > 0 ? MSGState.Single : MSGState.Muliti, r_length));
                                    Self.YieldLength -= (r_length + 18);
                                    Self.YieldOffset += (r_length + 18);
                                    continue;
                                }
                                else
                                {
                                    var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                    Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                    Self._yieldData = temBuffer;
                                    Self._yieldData_Length = Self.YieldLength;
                                    Self.YieldLength = 0;
                                    break;
                                }
                            }
                            var s_buffer = Self.ReceiveBuffer;
                            Self.ReceiveBuffer = ArrayPool<byte>.Shared.Rent(TCPListener<T>.BufferSize);
                            int temIndex = Self._sendIndex;
                            Self._sendIndex = length;
                            try
                            {
                                Self._self.Increment(nonce);
                                Self._gcm!.Encrypt(nonce, data, Self.ReceiveBuffer.AsSpan(Self._sendIndex + 18, length), Self.ReceiveBuffer.AsSpan(Self._sendIndex + 2, 16));
                                Unsafe.WriteUnaligned(ref Self.ReceiveBuffer[Self._sendIndex], (short)lengthFlag);
                                Self._sendIndex += (18 + length);
                            }
                            catch (Exception)
                            {

                                ArrayPool<byte>.Shared.Return(Self.ReceiveBuffer);
                                Self.ReceiveBuffer = s_buffer;
                                Self._sendIndex = temIndex;
                                Self._sendLock.Exit();
                                sendMessageList.Dispose();

                                return;
                            }
                            sendMessageList.Dispose();
                            var s = Get();
                            s.SetBuffer(s_buffer, 0, temIndex);
                            bool a;
                            try
                            {
                                a = Self.Socket.SendAsync(s);
                            }
                            catch (Exception)
                            {
                                ArrayPool<byte>.Shared.Return(Self.ReceiveBuffer);
                                Self.ReceiveBuffer = s_buffer;
                                Self._sendIndex = temIndex;
                                Self._sendLock.Exit();
                                Return(s);
                                return;
                            }
                            Self._sendLock.Exit();
                            if (!a)
                            {

                                ArrayPool<byte>.Shared.Return(s_buffer);
                                Return(s);
                            }

                            return;
                        }
                    }
                }
                internal readonly void SendMessagesByOtherSAEAToUndefine(Span<byte> messages, SafeMessageSAEA<T> other, UndefineState undefineState)
                {

                    Span<byte> nonce = stackalloc byte[12];
                    Span<byte> data;
                    int length, lengthFlag;
                    if (Unsafe.ReadUnaligned<short>(ref messages[0]) == messages.Length - 2)
                    {
                        data = messages[2..];
                        lengthFlag = messages.Length - 2;
                        length = lengthFlag;
                    }
                    else
                    {
                        data = messages;
                        lengthFlag = -messages.Length;
                        length = messages.Length;
                    }
                    Self._sendLock.Enter();
                    if (Self._sendIndex == 0)
                    {
                        if (_flag != Self._flag)
                        {
                            Self._sendLock.Exit();
                            other._undefineState = undefineState;
                            other.InvokeOnUndefine();
                            return;
                        }
                        SendBuffer buffer = new(length + 18);
                        var self = Self._self;
                        try
                        {
                            self.Increment(nonce);
                            Self._gcm!.Encrypt(nonce, data, buffer.Raw[18..], buffer.Raw[2..18]);
                            Unsafe.WriteUnaligned(ref buffer.Raw[0], (short)lengthFlag);
                        }
                        catch (Exception)
                        {
                            Self._sendLock.Exit();
                            buffer.Dispose();
                            other._undefineState = undefineState;
                            other.InvokeOnUndefine();
                            return;
                        }
                        Self._self = self;
                        other.SetBuffer(buffer._buffer, 0, buffer._length);
                        other._howAfterSend = HowAfterSend.undefined;
                        other._undefineState = UndefineState.UndefineAfterOtherSend;
                        other._state_undefineAfterOtherSend = undefineState;
                        other._socketIsOther = true;
                        other._isSendBuffer = true;
                        bool willRaiseEvent;
                        try
                        {
                            willRaiseEvent = Self.Socket.SendAsync(other);
                        }
                        catch (Exception)
                        {
                            Self._sendLock.Exit();
                            buffer.Dispose();
                            other._undefineState = undefineState;
                            other.InvokeOnUndefine();
                            return;
                        }
                        Self._sendLock.Exit();
                        if (!willRaiseEvent)
                        {
                            other.InvokeOnUndefine();
                        }
                        return;
                    }
                    else
                    {
                        if (Self._sendIndex + (18 + length) <= Self.ReceiveBuffer.Length)
                        {

                            while (Self.YieldLength > 0 && Self.YieldOffset < Self._sendIndex + 18 + length)
                            {
                                if (Self.YieldLength > 18)
                                {
                                    int r_lengthFlag = Unsafe.ReadUnaligned<short>(ref Self.ReceiveBuffer[Self.YieldOffset]);
                                    int r_length = r_lengthFlag > 0 ? r_lengthFlag : -r_lengthFlag;
                                    if (r_length + 18 > Self.ReceiveBuffer.Length || r_length == 0)
                                    {
                                        Self._sendLock.Exit();
                                        other._undefineState = undefineState;
                                        other.InvokeOnUndefine();
                                        return;
                                    }
                                    if (r_length + 18 > Self.YieldLength)
                                    {
                                        var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                        Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                        Self._yieldData = temBuffer;
                                        Self._yieldData_Length = Self.YieldLength;
                                        Self.YieldLength = 0;
                                        break;
                                    }
                                    var r_temBuffer = ArrayPool<byte>.Shared.Rent(r_length);
                                    try
                                    {
                                        Self._remote.Increment(nonce);

                                        Self._gcm!.Decrypt(nonce, Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 18, r_length), Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 2, 16), r_temBuffer.AsSpan(0, r_length));
                                    }
                                    catch (Exception)
                                    {
                                        Self._sendLock.Exit();
                                        ArrayPool<byte>.Shared.Return(r_temBuffer);
                                        other._undefineState = undefineState;
                                        other.InvokeOnUndefine();
                                        return;
                                    }
                                    Self._receiveMSGs.Enqueue(new MSG(r_temBuffer, r_lengthFlag > 0 ? MSGState.Single : MSGState.Muliti, r_length));
                                    Self.YieldLength -= (r_length + 18);
                                    Self.YieldOffset += (r_length + 18);
                                    continue;
                                }
                                else
                                {
                                    var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                    Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                    Self._yieldData = temBuffer;
                                    Self._yieldData_Length = Self.YieldLength;
                                    Self.YieldLength = 0;
                                    break;
                                }
                            }


                            try
                            {
                                Self._self.Increment(nonce);
                                Self._gcm!.Encrypt(nonce, data, Self.ReceiveBuffer.AsSpan(Self._sendIndex + 18, length), Self.ReceiveBuffer.AsSpan(Self._sendIndex + 2, 16));
                                Unsafe.WriteUnaligned(ref Self.ReceiveBuffer[Self._sendIndex], (short)lengthFlag);
                                Self._sendIndex += (18 + length);
                            }
                            catch (Exception)
                            {
                                Self._sendLock.Exit();
                                other._undefineState = undefineState;
                                other.InvokeOnUndefine();
                                return;
                            }
                            Self._sendLock.Exit();
                            other._undefineState = undefineState;
                            other.InvokeOnUndefine();
                            return;
                        }
                        else
                        {//=========================================================有问题  span要box再回环
                            while (Self.YieldLength > 0)
                            {
                                int messageLengthFlag = Unsafe.ReadUnaligned<short>(ref Self.ReceiveBuffer[Self.YieldOffset]);
                                int messageLength;
                                if (messageLengthFlag < 0)
                                {
                                    messageLength = -messageLengthFlag;
                                }
                                else
                                {
                                    messageLength = messageLengthFlag;
                                }
                                if (messageLength > Self.ReceiveBuffer.Length - 18 || messageLength == 0)
                                {
                                    Self._sendLock.Exit();
                                    other._undefineState = undefineState;
                                    Conditional.PrintWarning("接收的消息过长，无法放到缓冲区，链接已被强制断开");
                                    other.InvokeOnUndefine();
                                    return;
                                }



                                if (Self.YieldLength >= messageLength + 18)
                                {
                                    try
                                    {
                                        Self._remote.Increment(nonce);
                                    }
                                    catch (OverflowException)
                                    {
                                        Self._sendLock.Exit();
                                        other._undefineState = undefineState;
                                        other.InvokeOnUndefine();
                                        return;
                                    }
                                    var temBuffer = ArrayPool<byte>.Shared.Rent(messageLength);
                                    try
                                    {

                                        Self._gcm!.Decrypt(nonce, new Span<byte>(Self.ReceiveBuffer, Self.YieldOffset + 18, messageLength), new Span<byte>(Self.ReceiveBuffer, Self.YieldOffset + 2, 16), new Span<byte>(temBuffer, 0, messageLength));

                                    }
                                    catch (AuthenticationTagMismatchException)
                                    {
                                        Self._sendLock.Exit();
                                        other._undefineState = undefineState;
                                        Conditional.PrintWarning("解密验证不匹配，通信可能被篡改，链接已被强制断开");
                                        other.InvokeOnUndefine();

                                        return;
                                    }
                                    Self._receiveMSGs.Enqueue(new(temBuffer, messageLengthFlag > 0 ? MSGState.Single : MSGState.Muliti, messageLength));

                                    Self.YieldOffset += (messageLength + 18);
                                    Self.YieldLength -= (messageLength + 18);
                                    continue;
                                }
                                else
                                {
                                    Self._yieldData = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                    new Span<byte>(Self.ReceiveBuffer, Self.YieldOffset, Self.YieldLength).CopyTo(Self._yieldData);
                                    Self._yieldData_Length = Self.YieldLength;
                                    Self.YieldLength = 0;
                                    break;
                                }
                            }


                            var s_buffer = Self.ReceiveBuffer;
                            Self.ReceiveBuffer = ArrayPool<byte>.Shared.Rent(TCPListener<T>.BufferSize);
                            int temIndex = Self._sendIndex;
                            Self._sendIndex = length;
                            try
                            {
                                Self._self.Increment(nonce);
                                Self._gcm!.Encrypt(nonce, data, Self.ReceiveBuffer.AsSpan(Self._sendIndex + 18, length), Self.ReceiveBuffer.AsSpan(Self._sendIndex + 2, 16));
                                Unsafe.WriteUnaligned(ref Self.ReceiveBuffer[Self._sendIndex], (short)lengthFlag);
                                Self._sendIndex += (18 + length);
                            }
                            catch (Exception)
                            {

                                ArrayPool<byte>.Shared.Return(Self.ReceiveBuffer);
                                Self.ReceiveBuffer = s_buffer;
                                Self._sendIndex = temIndex;
                                Self._sendLock.Exit();
                                other._undefineState = undefineState;
                                other.InvokeOnUndefine();
                                return;
                            }
                            other.SetBuffer(s_buffer, 0, temIndex);
                            other._howAfterSend = HowAfterSend.undefined;
                            other._undefineState = UndefineState.UndefineAfterOtherSend;
                            other._state_undefineAfterOtherSend = undefineState;
                            other._socketIsOther = true;
                            other._isSendBuffer = true;
                            bool willRaiseEvent;
                            try
                            {
                                willRaiseEvent = Self.Socket.SendAsync(other);
                            }
                            catch (Exception)
                            {
                                ArrayPool<byte>.Shared.Return(Self.ReceiveBuffer);
                                Self.ReceiveBuffer = s_buffer;
                                Self._sendIndex = temIndex;
                                Self._sendLock.Exit();
                                other._undefineState = undefineState;
                                other.InvokeOnUndefine();
                                return;
                            }
                            Self._sendLock.Exit();
                            if (!willRaiseEvent)
                            {

                                other.InvokeOnUndefine();
                            }
                            return;
                        }
                    }
                }
                internal readonly void SendMessagesByOtherSAEAToUndefine(SendMessageList sendMessageList, SafeMessageSAEA<T> other, UndefineState undefineState)
                {
                    Span<byte> nonce = stackalloc byte[12];
                    Span<byte> data;
                    Span<byte> messages = sendMessageList.GetMessage();
                    int length, lengthFlag;
                    if (Unsafe.ReadUnaligned<short>(ref messages[0]) == messages.Length - 2)
                    {
                        data = messages[2..];
                        lengthFlag = messages.Length - 2;
                        length = lengthFlag;
                    }
                    else
                    {
                        data = messages;
                        lengthFlag = -messages.Length;
                        length = messages.Length;
                    }
                    Self._sendLock.Enter();
                    if (Self._sendIndex == 0)
                    {
                        if (_flag != Self._flag)
                        {
                            Self._sendLock.Exit();
                            sendMessageList.Dispose();
                            other._undefineState = undefineState;
                            other.InvokeOnUndefine();
                            return;
                        }
                        SendBuffer buffer = new(length + 18);
                        var self = Self._self;
                        try
                        {
                            self.Increment(nonce);
                            Self._gcm!.Encrypt(nonce, data, buffer.Raw[18..], buffer.Raw[2..18]);
                            Unsafe.WriteUnaligned(ref buffer.Raw[0], (short)lengthFlag);
                        }
                        catch (Exception)
                        {
                            Self._sendLock.Exit();
                            buffer.Dispose();
                            sendMessageList.Dispose();
                            other._undefineState = undefineState;
                            other.InvokeOnUndefine();
                            return;
                        }
                        sendMessageList.Dispose();
                        Self._self = self;
                        other.SetBuffer(buffer._buffer, 0, buffer._length);
                        other._howAfterSend = HowAfterSend.undefined;
                        other._undefineState = UndefineState.UndefineAfterOtherSend;
                        other._state_undefineAfterOtherSend = undefineState;
                        other._socketIsOther = true;
                        other._isSendBuffer = true;
                        bool willRaiseEvent;
                        try
                        {
                            willRaiseEvent = Self.Socket.SendAsync(other);
                        }
                        catch (Exception)
                        {
                            Self._sendLock.Exit();
                            buffer.Dispose();
                            other._undefineState = undefineState;
                            other.InvokeOnUndefine();
                            return;
                        }
                        Self._sendLock.Exit();
                        if (!willRaiseEvent)
                        {
                            other.InvokeOnUndefine();
                        }
                        return;
                    }
                    else
                    {
                        if (Self._sendIndex + (18 + length) <= Self.ReceiveBuffer.Length)
                        {

                            while (Self.YieldLength > 0 && Self.YieldOffset < Self._sendIndex + 18 + length)
                            {
                                if (Self.YieldLength > 18)
                                {
                                    int r_lengthFlag = Unsafe.ReadUnaligned<short>(ref Self.ReceiveBuffer[Self.YieldOffset]);
                                    int r_length = r_lengthFlag > 0 ? r_lengthFlag : -r_lengthFlag;
                                    if (r_length + 18 > Self.ReceiveBuffer.Length || r_length == 0)
                                    {
                                        Self._sendLock.Exit();
                                        sendMessageList.Dispose();
                                        other._undefineState = undefineState;
                                        other.InvokeOnUndefine();
                                        return;
                                    }
                                    if (r_length + 18 > Self.YieldLength)
                                    {
                                        var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                        Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                        Self._yieldData = temBuffer;
                                        Self._yieldData_Length = Self.YieldLength;
                                        Self.YieldLength = 0;
                                        break;
                                    }
                                    var r_temBuffer = ArrayPool<byte>.Shared.Rent(r_length);
                                    try
                                    {
                                        Self._remote.Increment(nonce);

                                        Self._gcm!.Decrypt(nonce, Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 18, r_length), Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 2, 16), r_temBuffer.AsSpan(0, r_length));
                                    }
                                    catch (Exception)
                                    {
                                        Self._sendLock.Exit();
                                        sendMessageList.Dispose();
                                        ArrayPool<byte>.Shared.Return(r_temBuffer);
                                        other._undefineState = undefineState;
                                        other.InvokeOnUndefine();
                                        return;
                                    }
                                    Self._receiveMSGs.Enqueue(new MSG(r_temBuffer, r_lengthFlag > 0 ? MSGState.Single : MSGState.Muliti, r_length));
                                    Self.YieldLength -= (r_length + 18);
                                    Self.YieldOffset += (r_length + 18);
                                    continue;
                                }
                                else
                                {
                                    var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                    Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                    Self._yieldData = temBuffer;
                                    Self._yieldData_Length = Self.YieldLength;
                                    Self.YieldLength = 0;
                                    break;
                                }
                            }


                            try
                            {
                                Self._self.Increment(nonce);
                                Self._gcm!.Encrypt(nonce, data, Self.ReceiveBuffer.AsSpan(Self._sendIndex + 18, length), Self.ReceiveBuffer.AsSpan(Self._sendIndex + 2, 16));
                                Unsafe.WriteUnaligned(ref Self.ReceiveBuffer[Self._sendIndex], (short)lengthFlag);
                                Self._sendIndex += (18 + length);
                            }
                            catch (Exception)
                            {
                                Self._sendLock.Exit();
                                other._undefineState = undefineState;
                                other.InvokeOnUndefine();
                                return;
                            }
                            Self._sendLock.Exit();
                            other._undefineState = undefineState;
                            other.InvokeOnUndefine();
                            return;
                        }
                        else
                        {
                            while (Self.YieldLength > 0)
                            {
                                if (Self.YieldLength > 18)
                                {
                                    int r_lengthFlag = Unsafe.ReadUnaligned<short>(ref Self.ReceiveBuffer[Self.YieldOffset]);
                                    int r_length = r_lengthFlag > 0 ? r_lengthFlag : -r_lengthFlag;
                                    if (r_length + 18 > Self.ReceiveBuffer.Length || r_length == 0)
                                    {
                                        Self._sendLock.Exit();
                                        other._undefineState = undefineState;
                                        other.InvokeOnUndefine();
                                        return;
                                    }
                                    if (r_length + 18 > Self.YieldLength)
                                    {
                                        var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                        Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                        Self._yieldData = temBuffer;
                                        Self._yieldData_Length = Self.YieldLength;
                                        Self.YieldLength = 0;
                                        break;
                                    }
                                    var r_temBuffer = ArrayPool<byte>.Shared.Rent(r_length);
                                    try
                                    {
                                        Self._remote.Increment(nonce);

                                        Self._gcm!.Decrypt(nonce, Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 18, r_length), Self.ReceiveBuffer.AsSpan(Self.YieldOffset + 2, 16),r_temBuffer.AsSpan(0, r_length) );
                                    }
                                    catch (Exception)
                                    {
                                        Self._sendLock.Exit();
                                        ArrayPool<byte>.Shared.Return(r_temBuffer);
                                        other._undefineState = undefineState;
                                        other.InvokeOnUndefine();
                                        return;
                                    }
                                    Self._receiveMSGs.Enqueue(new MSG(r_temBuffer, r_lengthFlag > 0 ? MSGState.Single : MSGState.Muliti, r_length));
                                    Self.YieldLength -= (r_length + 18);
                                    Self.YieldOffset += (r_length + 18);
                                    continue;
                                }
                                else
                                {
                                    var temBuffer = ArrayPool<byte>.Shared.Rent(Self.YieldLength);
                                    Self.ReceiveBuffer.AsSpan(Self.YieldOffset, Self.YieldLength).CopyTo(temBuffer);
                                    Self._yieldData = temBuffer;
                                    Self._yieldData_Length = Self.YieldLength;
                                    Self.YieldLength = 0;
                                    break;
                                }
                            }
                            var s_buffer = Self.ReceiveBuffer;
                            Self.ReceiveBuffer = ArrayPool<byte>.Shared.Rent(TCPListener<T>.BufferSize);
                            int temIndex = Self._sendIndex;
                            Self._sendIndex = length;
                            try
                            {
                                Self._self.Increment(nonce);
                                Self._gcm!.Encrypt(nonce, data, Self.ReceiveBuffer.AsSpan(Self._sendIndex + 18, length), Self.ReceiveBuffer.AsSpan(Self._sendIndex + 2, 16));
                                Unsafe.WriteUnaligned(ref Self.ReceiveBuffer[Self._sendIndex], (short)lengthFlag);
                                Self._sendIndex += (18 + length);
                            }
                            catch (Exception)
                            {

                                ArrayPool<byte>.Shared.Return(Self.ReceiveBuffer);
                                Self.ReceiveBuffer = s_buffer;
                                Self._sendIndex = temIndex;
                                Self._sendLock.Exit();
                                sendMessageList.Dispose();
                                other._undefineState = undefineState;
                                other.InvokeOnUndefine();
                                return;
                            }
                            sendMessageList.Dispose();
                            other.SetBuffer(s_buffer, 0, temIndex);
                            other._howAfterSend = HowAfterSend.undefined;
                            other._undefineState = UndefineState.UndefineAfterOtherSend;
                            other._state_undefineAfterOtherSend = undefineState;
                            other._socketIsOther = true;
                            other._isSendBuffer = true;
                            bool willRaiseEvent;
                            try
                            {
                                willRaiseEvent = Self.Socket.SendAsync(other);
                            }
                            catch (Exception)
                            {
                                ArrayPool<byte>.Shared.Return(Self.ReceiveBuffer);
                                Self.ReceiveBuffer = s_buffer;
                                Self._sendIndex = temIndex;
                                Self._sendLock.Exit();
                                other._undefineState = undefineState;
                                other.InvokeOnUndefine();
                                return;
                            }
                            Self._sendLock.Exit();
                            if (!willRaiseEvent)
                            {

                                other.InvokeOnUndefine();
                            }
                            return;
                        }
                    }
                }

            }

            public readonly ref struct ReceivedMessage
            {
                public readonly Span<byte> Raw;
                internal ReceivedMessage(Span<byte> raw)
                {
                    Raw = raw;
                }
                /// <summary>
                /// Box后，本条消息就可以通过SafeMessageSAEA自带的ReveivedMessage，Return，Over 用于异步处理
                /// 禁止重复调用
                /// </summary>
                /// <param name="safeMessageSAEA"></param>
                public readonly void Box(SafeMessageSAEA<T> safeMessage)
                {
                    safeMessage._receiveMessage_length = Raw.Length;
                    if (safeMessage._receiveBuffer is null)
                    {
                        safeMessage._receiveBuffer = StaticSafeMessageSAEA.ts_receiveBuffer;
                        StaticSafeMessageSAEA.ts_receiveBuffer = null;
                    }
                }
            }
        

            Nonce12_One _remote = new();
             Nonce12_Two _self = new();
            AesGcm? _gcm;

    
            UndefineState _undefineState;
            int _sendIndex;
            byte[]? _sendBuffer;
            int _sendBuffer_index;
            readonly Queue<MSG> _receiveMSGs = [];
            byte[]? _yieldData;
            int _yieldData_Length;
            byte[]? _receiveBuffer;
            /// <summary>
            /// 待处理起始索引，当前消息的总长度
            /// </summary>  
            int _receiveBuffer_index, _receiveBuffer_length;
            int _receiveMessage_length;
            volatile int _flag;
            UndefineState _state_undefineAfterOtherSend;
            readonly Lock _sendLock  = new();

            /// <summary>
            /// 注意：使用此方法之前请确保调用ReceivedMessage.Box
            /// </summary>
            /// <returns></returns>
            protected Memory<byte> CurrentReceivedMessage => new(_receiveBuffer, _receiveBuffer_index - _receiveMessage_length, _receiveMessage_length);

        
          


            #region ==================================================================因这些方法包含了执行逻辑与其他方法有强关联，所以下列方法打算要取消，但最终还是选择用异常机制代替（异常的意义）（静态异常优化）

            class NeedCloseException : Exception
            {
                static readonly NeedCloseException _exception = new();

                [DoesNotReturn]
                public static void Throw()
                {
                    throw _exception;
                }
            }
            /// <summary>
            /// 
            /// </summary>
            /// <exception cref="NeedCloseException"></exception>
            void DisposeCurrentMessage()
            {
                //======释放或检查当前消息
                if (_receiveBuffer is null)
                {
                    if (_receiveBuffer_index < _receiveBuffer_length)
                    {
                        if (_receiveBuffer_length - _receiveBuffer_index <= 2)
                        {
                            Conditional.PrintWarning("接收到了一个格式不对的复合消息");

                            NeedCloseException.Throw();
                 
                            return;
                        }
                        else
                        {

                            int messageLength = Unsafe.ReadUnaligned<short>(ref StaticSafeMessageSAEA.ts_receiveBuffer![_receiveBuffer_index]);
                            if (messageLength <= 0 || messageLength > _receiveBuffer_length - _receiveBuffer_index - 2)
                            {
                                Conditional.PrintWarning("接收到了一个格式不对的复合消息");
                                NeedCloseException.Throw();
                                return;
                            }
                        }
                    }
                    else if (_receiveBuffer_index == _receiveBuffer_length)
                    {
                        return;
                    }
                    else
                    {
                        Conditional.PrintWarning($"发现漏洞：当前接收的消息 Index（{_receiveBuffer_index}）大于length（{_receiveBuffer_length}）");
                        NeedCloseException.Throw();
                        return;
                    }
                }
                else
                {
                    if (_receiveBuffer_index < _receiveBuffer_length)
                    {
                        if (_receiveBuffer_length - _receiveBuffer_index <= 2)
                        {
                            Conditional.PrintWarning("接收到了一个格式不对的复合消息");
                            NeedCloseException.Throw();
                            return;
                        }
                        else
                        {
                            int messageLength = Unsafe.ReadUnaligned<short>(ref _receiveBuffer[_receiveBuffer_index]);
                            if (messageLength <= 0 || messageLength > _receiveBuffer_length - _receiveBuffer_index - 2)
                            {
                                Conditional.PrintWarning("接收到了一个格式不对的复合消息");
                                NeedCloseException.Throw();
                                return;
                            }
                        }
                    }
                    else if (_receiveBuffer_index == _receiveBuffer_length)
                    {
                        ArrayPool<byte>.Shared.Return(_receiveBuffer);
                        _receiveBuffer = null;
                    }
                    else
                    {
                        Conditional.PrintWarning($"发现漏洞：当前接收的消息（已Box到类中）Index（{_receiveBuffer_index}）大于length（{_receiveBuffer_length}）");
                        NeedCloseException.Throw();
                        return;
                    }
                }
            }
            /// <summary>
            /// 
            /// </summary>
            /// <param name="isSingle"></param>
            /// <param name="sendMessage"></param>
            /// <exception cref="OverflowException"></exception>
            void EncryptSendBufferX()
            {
                var sendMessage = GetSendMessage(out int length);
                Span<byte> nonce = stackalloc byte[12];

                _self.Increment(nonce);

                _gcm!.Encrypt(nonce, sendMessage, new Span<byte>(ReceiveBuffer, _sendIndex + 18, sendMessage.Length), new Span<byte>(ReceiveBuffer, _sendIndex + 2, 16));


                Unsafe.WriteUnaligned(ref ReceiveBuffer[_sendIndex], (short)(length));
                _sendIndex += (18 + sendMessage.Length);
            }


            #endregion



            /// <summary>
            /// 每条消息带有2字节的消息头，如添加一条16字节的消息，则会消耗缓冲区18字节的空间
            /// </summary>
            protected void SendBuffer_Init(int length)
            {
                _sendBuffer_index = 0;
                if (StaticSafeMessageSAEA.ts_sendBuffer is null) StaticSafeMessageSAEA.ts_sendBuffer = ArrayPool<byte>.Shared.Rent(length);
                else
                {
                    if (StaticSafeMessageSAEA.ts_sendBuffer.Length < length)
                    {
                        ArrayPool<byte>.Shared.Return(StaticSafeMessageSAEA.ts_sendBuffer);
                        StaticSafeMessageSAEA.ts_sendBuffer = ArrayPool<byte>.Shared.Rent(length);
                    }
                }
            }

            /// <summary>
            /// 此方法用于Box之前
            /// </summary>
            /// <param name="messageLength"></param>
            /// <returns></returns>
            public Span<byte> SendBuffer_AddMessageSpan(int messageLength)
            {

                Unsafe.WriteUnaligned(ref StaticSafeMessageSAEA.ts_sendBuffer![_sendBuffer_index], (short)messageLength);

                _sendBuffer_index += (2 + messageLength);

                return new Span<byte>(StaticSafeMessageSAEA.ts_sendBuffer, _sendBuffer_index - messageLength, messageLength);
            }
            /// <summary>
            /// 此方法用于Box之后
            /// </summary>
            /// <param name="messageLength"></param>
            /// <returns></returns>
            public Memory<byte> SendBuffer_AddMessageMemory(int messageLength)
            {
#pragma warning disable CS8602 // 解引用可能出现空引用。
                Unsafe.WriteUnaligned(ref _sendBuffer[_sendBuffer_index], (short)messageLength);
#pragma warning restore CS8602 // 解引用可能出现空引用。
                _sendBuffer_index += (2 + messageLength);

                return new Memory<byte>(_sendBuffer, _sendBuffer_index - messageLength, messageLength);
            }
            Span<byte> GetSendMessage(out int length)
            {


                byte[] sendBuffer = _sendBuffer ?? StaticSafeMessageSAEA.ts_sendBuffer!;




                if (Unsafe.ReadUnaligned<short>(ref sendBuffer[0]) + 2 < _sendBuffer_index)
                {
                    //==============================复合消息

                    length = -_sendBuffer_index;
                    return new Span<byte>(sendBuffer, 0, _sendBuffer_index);
                }
                else
                {
                    //==========单消息
                    length = _sendBuffer_index - 2;
                    return new Span<byte>(sendBuffer, 2, length);
                }

            }
            Span<byte> GetSendBuffer()
            {
                byte[] sendBuffer = _sendBuffer ?? StaticSafeMessageSAEA.ts_sendBuffer!;
                return new Span<byte>(sendBuffer, 0, _sendBuffer_index);
            }
            /// <summary>
            /// 如果发送消息涉及到线程切换，请调用Box
            /// </summary>
            protected void SendBuffer_Box()
            {
                if (_sendBuffer is null)
                {
                    _sendBuffer = StaticSafeMessageSAEA.ts_sendBuffer;
                    StaticSafeMessageSAEA.ts_sendBuffer = null;
                }
            }
            void ReceiveBuffer_Box()
            {
                if (_receiveBuffer_index != _receiveBuffer_length)
                {
                    _receiveBuffer ??= StaticSafeMessageSAEA.ts_receiveBuffer;
                }
            }
            void SendBuffer_Dispose()
            {
                if (_sendBuffer is not null)
                {
                    ArrayPool<byte>.Shared.Return(_sendBuffer);
                    _sendBuffer = null;
                }
            }

            /// <summary>
            /// sendBuffer发送给自己
            /// </summary>
            /// <exception cref="ArgumentOutOfRangeException"></exception>
            /// <exception cref="NotImplementedException"></exception>
            protected void ReturnSendBuffer()
            {
                try
                {
                    DisposeCurrentMessage();
                }
                catch (NeedCloseException)
                {
              
                    Close();
           
                    return;
                }
                Span<byte> sendMessage = GetSendMessage(out int length);

                _sendLock.Enter();

            A:
                if (YieldLength==0)
                {
                    //=====接收缓冲区已无待处理数据，需要将数据全部发送出去
                    if (_sendIndex + sendMessage.Length + 18 <= ReceiveBuffer.Length)
                    {
                        try
                        {
                            EncryptSendBufferX();
                        }
                        catch (OverflowException)
                        {
                            Close();
                            _sendLock.Exit();
                            return;
                        }
                      

                        SendBuffer_Dispose();
                        if (_receiveBuffer_index == _receiveBuffer_length)
                        {
                            //当前接收的消息已处理完毕

                            if (_receiveMSGs.Count == 0)
                            {
                                //========数据都已处理完


                                int sendIndex = _sendIndex;
                                _sendIndex = 0;
                                if (_yieldData is null)
                                {
                                    SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                                        _sendLock.Exit();
                                        OnDisconnected();

                                        return;
                                    }
                                    catch (Exception e)
                                    {
                                        _sendLock.Exit();
                                        Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                                        Disconnect();
                                        return;
                                    }
                                    _sendLock.Exit();
                                    if (!willRaiseEvent)
                                    {
                                        if (SocketError == SocketError.Success)
                                        {
                                            Return();
                                        }
                                        else if (SocketError == SocketError.OperationAborted)
                                        {
                                            UserToken = default;
                                            OnDisconnected();
                                        }
                                        else
                                        {
                                            Disconnect();
                                        }
                                    }
                                }
                                else
                                {
                                   
                                    _undefineState = UndefineState.ContinueYieldData;
                                    SetBuffer(0, sendIndex);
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
                                        _sendLock.Exit();
                                        OnDisconnected();
                                        return;
                                    }
                                    catch (Exception e)
                                    {
                                        _sendLock.Exit();
                                        Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                                        Disconnect();
                                        return;
                                    }
                                    _sendLock.Exit();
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
                                return;
                            }
                            else
                            {
                                var msg = _receiveMSGs.Dequeue();
                                _sendLock.Exit();
                                if (msg.State == MSGState.Single)
                                {
                                    _receiveBuffer = msg.Raw;
                                    _receiveBuffer_index = msg.Length;
                                    _receiveBuffer_length = msg.Length;
                                    InvokeOnReceivedMessage(msg.Raw, 0, msg.Length);
                                    return;
                                }
                                else
                                {
                                    _receiveBuffer = msg.Raw;
                                    _receiveBuffer_length = msg.Length;
                                    int firstlength = Unsafe.ReadUnaligned<short>(ref msg.Raw[0]);
                                    _receiveBuffer_index = 2 + firstlength;
                                    InvokeOnReceivedMessage(msg.Raw, 2, firstlength);
                                    return;
                                }
                            }
                        }
                        else
                        {
                            _sendLock.Exit();
#pragma warning disable CS8600 // 将 null 字面量或可能为 null 的值转换为非 null 类型。
                            byte[] receiveBuffer = _receiveBuffer ?? StaticSafeMessageSAEA.ts_receiveBuffer;
#pragma warning restore CS8600 // 将 null 字面量或可能为 null 的值转换为非 null 类型。
#pragma warning disable CS8602 // 解引用可能出现空引用。
                            int messageLength = Unsafe.ReadUnaligned<short>(ref receiveBuffer[_receiveBuffer_index]);
#pragma warning restore CS8602 // 解引用可能出现空引用。
                            _receiveBuffer_index += (2 + messageLength);
                    
                            InvokeOnReceivedMessage(receiveBuffer, _receiveBuffer_index - messageLength, messageLength);
                            return;
                        }
                    }
                    else
                    {
                        if (_sendIndex == 0)
                        {
                            _sendLock.Exit();
                            throw new ArgumentOutOfRangeException("发送的消息长度大于缓冲区长度");
                        }
                        int sendIndex = _sendIndex;
                        _sendIndex = 0;
                        SendBuffer_Box();
                        ReceiveBuffer_Box();
                        _undefineState = UndefineState.ReturnSendBuffer;

                        SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                            _sendLock.Exit();
                            OnDisconnected();
                            return;
                        }
                        catch (Exception e)
                        {
                            _sendLock.Exit();
                            Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                            Disconnect();
                            return;
                        }
                        _sendLock.Exit();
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
                        return;
                    }
                }
                else if (YieldLength>0)
                {

                    //=====接收缓冲区还有待处理数据
                    if (_sendIndex + sendMessage.Length + 18 <= YieldOffset)
                    {
                        try
                        {
                            EncryptSendBufferX();
                        }
                        catch (OverflowException)
                        {
                            _sendLock.Exit();
                            Close();
                            return;
                        }
                        SendBuffer_Dispose();

                        if (_receiveBuffer_index == _receiveBuffer_length)
                        {
                            //当前接收的消息已处理完毕

                            if (_receiveMSGs.Count == 0)
                            {
                                //========数据都已处理完
                                _sendLock.Exit();
                                InvokeOnReceived();
                                return;
                            }
                            else
                            {
                                var msg = _receiveMSGs.Dequeue();
                                _sendLock.Exit();
                                if (msg.State == MSGState.Single)
                                {
                                    _receiveBuffer = msg.Raw;
                                    _receiveBuffer_length = msg.Length;
                                    _receiveBuffer_index = msg.Length;
                                    InvokeOnReceivedMessage(msg.Raw, 0, msg.Length);
                                    return;
                                }
                                else
                                {
                                    _receiveBuffer = msg.Raw;
                                    _receiveBuffer_length = msg.Length;
                                    int firstlength = Unsafe.ReadUnaligned<short>(ref msg.Raw[0]);
                                    _receiveBuffer_index = 2 + firstlength;
                                    InvokeOnReceivedMessage(msg.Raw, 2, firstlength);
                                    return;
                                }
                            }
                        }
                        else 
                        {
                            _sendLock.Exit();
                            //=======================================================================================
                            byte[] receiveBuffer = _receiveBuffer ?? StaticSafeMessageSAEA.ts_receiveBuffer!;

                            int messageLength = Unsafe.ReadUnaligned<short>(ref receiveBuffer[_receiveBuffer_index]);
                            _receiveBuffer_index += (2 + messageLength);
                            InvokeOnReceivedMessage(receiveBuffer, _receiveBuffer_index - messageLength, messageLength);
                            return;
                        }
                    }
                    else
                    {
                        if (YieldLength <= 18)
                        {
                            _yieldData = ArrayPool<byte>.Shared.Rent(YieldLength);
                            new Span<byte>(ReceiveBuffer, YieldOffset, YieldLength).CopyTo(_yieldData);
                            _yieldData_Length = YieldLength;
                            YieldLength = 0;
                            goto A;
                        }
                        else
                        {
                            int messageLengthFlag = Unsafe.ReadUnaligned<short>(ref ReceiveBuffer[YieldOffset]);
                            int messageLength;
                            if (messageLengthFlag < 0)
                            {
                                messageLength = -messageLengthFlag;
                            }
                            else
                            {
                                messageLength = messageLengthFlag;
                            }
                            if (messageLength > ReceiveBuffer.Length - 18|| messageLength==0)
                            {
                                _sendLock.Exit();
                                Close();
                                Conditional.PrintWarning("接收的消息过长，无法放到缓冲区，链接已被强制断开");
                                return;
                            }

              

                            if (YieldLength >= messageLength + 18)
                            {
                                Span<byte> nonce = stackalloc byte[12];
                                try
                                {
                                    _remote.Increment(nonce);
                                }
                                catch (OverflowException)
                                {
                                    _sendLock.Exit();
                                    Close();
                                    return;
                                }
                                var temBuffer = ArrayPool<byte>.Shared.Rent(messageLength);
                                try
                                {

                                    _gcm!.Decrypt(nonce, new Span<byte>(ReceiveBuffer, YieldOffset + 18, messageLength), new Span<byte>(ReceiveBuffer, YieldOffset + 2, 16), new Span<byte>(temBuffer, 0, messageLength));

                                }
                                catch (AuthenticationTagMismatchException)
                                {
                                    _sendLock.Exit();
                                    Close();
                                    Conditional.PrintWarning("解密验证不匹配，通信可能被篡改，链接已被强制断开");
                                    return;
                                }
                                _receiveMSGs.Enqueue(new(temBuffer, messageLengthFlag>0?MSGState.Single:MSGState.Muliti, messageLength));

                                YieldOffset += (messageLength + 18);
                                YieldLength -= (messageLength + 18);
                                goto A;
                            }
                            else
                            {
                                _yieldData = ArrayPool<byte>.Shared.Rent(YieldLength);
                                new Span<byte>(ReceiveBuffer, YieldOffset, YieldLength).CopyTo(_yieldData);
                                _yieldData_Length = YieldLength;
                                YieldLength = 0;
                                goto A;
                            }


                        }
                    }
                }
                else
                {
                    _sendLock.Exit();
                    throw new NotImplementedException($"ReturnSendBuffer中遇到无法处理的情况：{YieldLength}(yieldLength)");
                }
            }



            /// <summary>
            /// sendBuffer发送给自己，SendMessageList.Share发送给其他
            /// </summary>
            /// <param name="other"></param>
            /// <param name="otherMessages">请用StackSendMessageList 生成</param>
            protected void ReturnSendBuffer(SafeMessageConsole other,Span<byte>messages)
            {
                SendBuffer_Box();
                ReceiveBuffer_Box();
                other.SendMessagesByOtherSAEAToUndefine(messages,this, UndefineState.ReturnSendBuffer);
            }

         
            /// <summary>
            /// sendBuffer发送给自己，SendMessageList发送给其他
            /// </summary>
            /// <param name="other"></param>
            /// <param name="otherMessages"></param>
            protected void ReturnSendBuffer(SafeMessageConsole other, SendMessageList otherMessage)
            {
                SendBuffer_Box();
                ReceiveBuffer_Box();
                other.SendMessagesByOtherSAEAToUndefine( otherMessage, this, UndefineState.ReturnSendBuffer);
            }
    
            /// <summary>
            /// sendBuffer发送给其他
            /// </summary>
            /// <param name="other"></param>
            protected void ReturnSendBufferToOther(SafeMessageConsole other)
            {
                try
                {
                    DisposeCurrentMessage();
                }
                catch (NeedCloseException)
                {
                    Close();
                    return;
                }
              
                other.SendMessagesByOtherSAEAToUndefine(GetSendBuffer(),this,UndefineState.DisposeSendBufferAndNextReceivedMessage);
            }
            /// <summary>
            /// 不用sendBuffer，span发送给其他
            /// </summary>
            /// <param name="other"></param>
            /// <param name="otherMessages">请用StackSendMessageList 生成</param>
            protected void ReturnToOther(SafeMessageConsole other, Span<byte> otherMessage)
            {
                try
                {
                    DisposeCurrentMessage();
                }
                catch (NeedCloseException)
                {
                    Close();
                    return;
                }
             
                other.SendMessagesByOtherSAEAToUndefine(otherMessage, this, UndefineState.NextReceivedMessage);
            }
            protected void ReturnEmpty()
            {
                try
                {
                    DisposeCurrentMessage();
                }
                catch (NeedCloseException)
                {
                    Close();
                    return;
                }
                NextReceivedMessage();
            }

            protected void OverEmpty()
            {
                _sendLock.Enter();
                if (_sendIndex > 0)
                {
                    int sendIndex = _sendIndex;
                    _sendIndex = 0;
                    _undefineState = UndefineState.Disconnect;
                    SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                        _sendLock.Exit();
                        OnDisconnected();
                        return;
                    }
                    catch (Exception e)
                    {
                        _sendLock.Exit();
                        Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                        Disconnect();
                        return;
                    }
                    _sendLock.Exit();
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
                else
                {
                    _sendLock.Exit();
                    try
                    {
                        Socket.Shutdown(SocketShutdown.Both);
                    }
                    catch (ObjectDisposedException)
                    {
                        UserToken = null;
                        OnDisconnected();
                        return;
                    }
                    Disconnect();
                }
            }

            protected void OverSendBuffer()
            {
            
                var sendMessage = GetSendMessage(out _);
                _sendLock.Enter();
                if (sendMessage.Length + 18 + _sendIndex > ReceiveBuffer.Length)
                {
                    if (_sendIndex == 0)
                    {
                        _sendLock.Exit();
                        throw new ArgumentOutOfRangeException("发送的消息长度大于缓冲区长度");
                    }
                    else
                    {
                        SendBuffer_Box();
                        _undefineState = UndefineState.OverSendBuffer;
                        int sendIndex = _sendIndex;
                        _sendIndex = 0;
                        SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                            _sendLock.Exit();
                            OnDisconnected();
                            return;
                        }
                        catch (Exception e)
                        {
                            _sendLock.Exit();
                            Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                            Disconnect();
                            return;
                        }
                        _sendLock.Exit();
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
                }
                else
                {
                    try
                    {
                        EncryptSendBufferX();
                    }
                    catch (OverflowException)
                    {
                        _sendLock.Exit();
                        Close();
                        return;
                    }
                    _undefineState = UndefineState.Disconnect;
                    int sendIndex = _sendIndex;
                    _sendIndex = 0;
                    SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                        _sendLock.Exit();
                        OnDisconnected();
                        return;
                    }
                    catch (Exception e)
                    {
                        _sendLock.Exit();
                        Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                        Disconnect();
                        return;
                    }
                    _sendLock.Exit();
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
            }
            protected void OverSendBufferToOther(SafeMessageConsole other)
            {
                other.SendMessagesByOtherSAEAToUndefine(GetSendBuffer(), this, UndefineState.DisposeSendBufferAndOverEmpty);
            }
            protected void OverSendBuffer(SafeMessageConsole other,Span<byte> otherMessage)
            {
                SendBuffer_Box();
                other.SendMessagesByOtherSAEAToUndefine(otherMessage, this, UndefineState.OverSendBuffer);

            }
            protected void OverSendBuffer(SafeMessageConsole other, SendMessageList otherMessage)
            {
                SendBuffer_Box();
                other.SendMessagesByOtherSAEAToUndefine(otherMessage, this, UndefineState.OverSendBuffer);
                
            }
            protected void OverToOther(SafeMessageConsole other, Span<byte> otherMessage)
            {
                other.SendMessagesByOtherSAEAToUndefine(otherMessage, this, UndefineState.OverEmpty);

            }

        

         //======================================================================================
            protected sealed override void OnReceived()
            {
           
                var ReceiveBuffer = this.ReceiveBuffer;
                if (_gcm is null)
                {
                    //===还未协商密钥，如果客户端发送的密钥哈希属于旧密钥，则服务器回复527字节的新密钥，链接不会断，客户端可以使用新密钥重新发起请求
                    //16+64
                    if (YieldLength == 272)
                    {
                        var keyRSA = ThreadStatic<Key_RSA>.Value;

                        if (keyRSA.Hash == Unsafe.ReadUnaligned<PublicHash>(ref ReceiveBuffer[YieldOffset]))
                        {
                            StaticSafeMessageSAEA.ts_buffer_key ??= new byte[64];
                            try
                            {
                                keyRSA.rsa.Decrypt(new Span<byte>(ReceiveBuffer, YieldOffset + 16, 256), StaticSafeMessageSAEA.ts_buffer_key, RSAEncryptionPadding.OaepSHA256);
                            }
                            catch (Exception)
                            {
                            
                                Close();
                                return;
                            }
                            var (key, SelfPublicKey) = ECDiffieHellman.DeriveKeyFromSHA256(StaticSafeMessageSAEA.ts_buffer_key);
                            _gcm = new(key, 16);
                            _flag++;
                            OnSafe(new(_flag,this));
                     
                            ReceiveBuffer[0] = StaticSafeMessageSAEA.s_value_LoginSuccess;
                            SelfPublicKey.AsSpan().CopyTo(new Span<byte>(ReceiveBuffer, 1, 64));
                            Return( 0, 65);
                            Conditional.PrintDebug("一条链接已成功加密");
                            
                        }
                        else
                        {
                            var oldKey = ThreadStatic<OldKey_RSA>.Value;
                            if (oldKey.rsa is null)
                            {
                            
                                Conditional.PrintDebug("一条链接因请求密钥不匹配且当前无旧密钥缓存 被关闭");
                                Close();
                            }
                            else
                            {
                                if (oldKey.Hash == Unsafe.ReadUnaligned<PublicHash>(ref ReceiveBuffer[YieldOffset]))
                                {
                                    Conditional.PrintDebug("一条链接使用的密钥过期，与缓存的旧密钥匹配，已发送对端新的密钥");
                                    Return(s_publicRaw);
                                }
                                else
                                {
                                    Conditional.PrintDebug("一条链接使用的密钥与当前密钥和缓存的旧密钥都不匹配，被关闭");
                                    Close();
                                }
                            }

                        }
                    }
                    else if (YieldLength < 272)
                    {
                        Conditional.PrintDebug("接收的密钥不全，已重新继续接收");

                        Continue(YieldOffset, YieldLength);
                    }
                    else
                    {
                        Conditional.PrintWarning("接收的密钥大于指定长度，链接被关闭");
                        Close();
                    }
                }
                else
                {
                    _sendLock.Enter();
                    if (_receiveMSGs.Count > 0)
                    {
                        var msg = _receiveMSGs.Dequeue();
                        _sendLock.Exit();
                        _receiveBuffer = msg.Raw;
                        if (msg.State == MSGState.Single)
                        {
                            _receiveBuffer = msg.Raw;
                            _receiveBuffer_length = msg.Length;
                            _receiveBuffer_index = msg.Length;
                            InvokeOnReceivedMessage(msg.Raw, 0, msg.Length);
                            return;
                        }
                        else
                        {
                            _receiveBuffer = msg.Raw;
                            _receiveBuffer_length = msg.Length;
                            int firstlength = Unsafe.ReadUnaligned<short>(ref msg.Raw[0]);
                            _receiveBuffer_index = 2 + firstlength;
                            InvokeOnReceivedMessage(msg.Raw, 2, firstlength);
                            return;
                        }
                    }
                    if (YieldLength == 0)
                    {
                        if (_sendIndex > 0)
                        {
                            int sendIndex = _sendIndex;
                            _sendIndex = 0;
                            if (_yieldData is null)
                            {
                                if (YieldLength > 0)
                                {
                                    _sendLock.Exit();
                                    InvokeOnReceived();
                                    return;
                                }
                                else if (YieldLength == 0)
                                {
                                    SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                                        _sendLock.Exit();
                                        OnDisconnected();
                                        return;
                                    }
                                    catch (Exception e)
                                    {
                                        _sendLock.Exit();
                                        Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                                        Disconnect();
                                        return;
                                    }
                                    _sendLock.Exit();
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
                                    return;
                                }
                                else
                                {
                                    _sendLock.Exit();
                                    throw new NotImplementedException($"开始执行下一个消息时，遇到未定义事件：{YieldLength}(yieldLength)");
                                }

                            }
                            else
                            {
                                _undefineState = UndefineState.ContinueYieldData;
                                SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                                    _sendLock.Exit();
                                    OnDisconnected();
                                    return;
                                }
                                catch (Exception e)
                                {
                                    _sendLock.Exit();
                                    Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                                    Disconnect();
                                    return;
                                }
                                _sendLock.Exit();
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
                            return;
                        }
                        else
                        {
                            _sendLock.Exit();
                            if (_yieldData is null)
                            {

                                if (YieldLength == 0) Return();
                                else InvokeOnReceived();
                            }
                            else
                            {
                                _undefineState = UndefineState.ContinueYieldData;
                                ContinueYieldData();
                                return;
                            }
                        }
                        return;
                    }

                    if (YieldLength <= 18)
                    {
                        if (_sendIndex > 0)
                        {
                            _undefineState = UndefineState.Continue;

                            int sendIndex = _sendIndex;
                            _sendIndex = 0;
                            SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                                _sendLock.Exit();
                                OnDisconnected();
                                return;
                            }
                            catch (Exception e)
                            {
                                _sendLock.Exit();
                                Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                                Disconnect();
                                return;
                            }
                            _sendLock.Exit();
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
                        else
                        {
                            _sendLock.Exit();

                            Continue(YieldOffset, YieldLength);
                        }


                        return;
                    }
                    
                    int messageLength = Unsafe.ReadUnaligned<short>(ref ReceiveBuffer[YieldOffset]);
                    if (messageLength > 0)
                    {
                        //=========单消息

                        if (messageLength > (ReceiveBuffer.Length-18))
                        {
                            _sendLock.Exit();
                            //=====消息长度超出接收缓冲区大小
                            Close();
                            return;
                        }

                        if (messageLength == YieldLength-18)
                        {
                            Span<byte> nonce=stackalloc byte[12];
                            try
                            {
                                _remote.Increment(nonce);
                            }
                            catch (OverflowException)
                            {
                                _sendLock.Exit();
                                Close();
                                return;
                            }
                 
                            if (StaticSafeMessageSAEA.ts_receiveBuffer is null)
                            {
                                StaticSafeMessageSAEA.ts_receiveBuffer = ArrayPool<byte>.Shared.Rent(messageLength);
                            }
                            else
                            {
                                if (StaticSafeMessageSAEA.ts_receiveBuffer.Length < messageLength)
                                {
                                    ArrayPool<byte>.Shared.Return(StaticSafeMessageSAEA.ts_receiveBuffer);
                                    StaticSafeMessageSAEA.ts_receiveBuffer = ArrayPool<byte>.Shared.Rent(messageLength); 
                                }
                            }
                            try
                            {
                                _gcm.Decrypt(nonce, new Span<byte>(ReceiveBuffer, YieldOffset + 18, messageLength), new Span<byte>(ReceiveBuffer, YieldOffset + 2, 16), StaticSafeMessageSAEA.ts_receiveBuffer.AsSpan(0,messageLength));
                            }
                            catch (AuthenticationTagMismatchException)
                            {
                                _sendLock.Exit();
                                Close();
                                Conditional.PrintWarning("解密验证不匹配，通信可能被篡改，链接已被强制断开");
                                return;
                            }
                            //==========================添加message状态
                            YieldLength = 0;
                            _sendLock.Exit();
                            _receiveBuffer_length = messageLength;
                            _receiveBuffer_index = messageLength;
                            InvokeOnReceivedMessage(StaticSafeMessageSAEA.ts_receiveBuffer, 0,messageLength);
                            return;
                        }
                        else if (messageLength < YieldLength-18)
                        {
                            Span<byte> nonce = stackalloc byte[12];
                            try
                            {
                                _remote.Increment(nonce);
                            }
                            catch (OverflowException)
                            {
                                _sendLock.Exit();
                                Close();
                                return;
                            }

                            if (StaticSafeMessageSAEA.ts_receiveBuffer is null)
                            {
                                StaticSafeMessageSAEA.ts_receiveBuffer = ArrayPool<byte>.Shared.Rent(messageLength);
                            }
                            else
                            {
                                if (StaticSafeMessageSAEA.ts_receiveBuffer.Length <messageLength)
                                {
                                    ArrayPool<byte>.Shared.Return(StaticSafeMessageSAEA.ts_receiveBuffer);
                                    StaticSafeMessageSAEA.ts_receiveBuffer = ArrayPool<byte>.Shared.Rent(messageLength);
                                }
                            }

                            try
                            {
                                _gcm.Decrypt(nonce, new Span<byte>(ReceiveBuffer, YieldOffset + 18, messageLength), new Span<byte>(ReceiveBuffer, YieldOffset + 2, 16), StaticSafeMessageSAEA.ts_receiveBuffer.AsSpan(0,messageLength));
                            }
                            catch (AuthenticationTagMismatchException)
                            {
                                _sendLock.Exit();
                                Close();
                                Conditional.PrintWarning("解密验证不匹配，通信可能被篡改，链接已被强制断开");
                                return;
                            }
                            //============================
                            YieldOffset = YieldOffset + messageLength + 18;
                            YieldLength = YieldLength - messageLength - 18;
                            _sendLock.Exit();
                            _receiveBuffer_length = messageLength;
                            _receiveBuffer_index = messageLength;
                            InvokeOnReceivedMessage(StaticSafeMessageSAEA.ts_receiveBuffer, 0, messageLength);
                            return;
                        }
                        else
                        {
                            if (_receiveMSGs.Count > 0)
                            {
                                _yieldData = ArrayPool<byte>.Shared.Rent(YieldLength);
                                _yieldData_Length = YieldLength;
                                ReceiveBuffer.AsSpan(YieldOffset, YieldLength).CopyTo(_yieldData);
                                YieldLength = 0;
                                _sendLock.Exit();
                                NextReceivedMessage();
                                return;
                            }
                            else
                            {
                                if (_sendIndex > 0)
                                {
                                    _undefineState = UndefineState.Continue;

                                    int sendIndex = _sendIndex;
                                    _sendIndex = 0;
                                    SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                                        _sendLock.Exit();
                                        OnDisconnected();
                                        return;
                                    }
                                    catch (Exception e)
                                    {
                                        _sendLock.Exit();
                                        Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                                        Disconnect();
                                        return;
                                    }
                                    _sendLock.Exit();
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
                                else
                                {
                                    _sendLock.Exit();
                                    Continue(YieldOffset, YieldLength);
                                }
                            }
                            return;
                        }
                    }
                    else 
                    {
                      
                        //========复合消息
                        messageLength = -messageLength;

                        if ((messageLength+18) > ReceiveBuffer.Length|| messageLength ==0)
                        {
                            _sendLock.Exit();
                            //=====消息长度超出接收缓冲区大小或消息长度为0
                            Close();
                            return;
                        }
                        if (messageLength == YieldLength - 18)
                        {
                            Span<byte> nonce = stackalloc byte[12];
                            try
                            {
                                _remote.Increment(nonce);
                            }
                            catch (OverflowException)
                            {
                                _sendLock.Exit();
                                Close();
                                return;
                            }

                            if (StaticSafeMessageSAEA.ts_receiveBuffer is null)
                            {
                                StaticSafeMessageSAEA.ts_receiveBuffer = ArrayPool<byte>.Shared.Rent(messageLength);
                            }
                            else
                            {
                                if (StaticSafeMessageSAEA.ts_receiveBuffer.Length < messageLength)
                                {
                                    ArrayPool<byte>.Shared.Return(StaticSafeMessageSAEA.ts_receiveBuffer);
                                    StaticSafeMessageSAEA.ts_receiveBuffer = ArrayPool<byte>.Shared.Rent(messageLength);
                                }
                            }
                            try
                            {
                                _gcm.Decrypt(nonce, new Span<byte>(ReceiveBuffer, YieldOffset + 18, messageLength), new Span<byte>(ReceiveBuffer, YieldOffset + 2, 16), StaticSafeMessageSAEA.ts_receiveBuffer.AsSpan(0,messageLength));
                            }
                            catch (AuthenticationTagMismatchException)
                            {
                                _sendLock.Exit();
                                Close();
                                Conditional.PrintWarning("解密验证不匹配，通信可能被篡改，链接已被强制断开");
                                return;
                            }
                            //======================添加message状态
                            YieldLength = 0;
                            _sendLock.Exit();
                            _receiveBuffer_length = messageLength;

                            int firstMessage_length = Unsafe.ReadUnaligned<short>(ref StaticSafeMessageSAEA.ts_receiveBuffer[0]);

                            if (firstMessage_length <= messageLength - 2)
                            {
                                if (firstMessage_length <= 0)
                                {
                                    Close();
                                    return;
                                }
                                _receiveBuffer_index = firstMessage_length+2;
                            }
                            else
                            {
                                Close();
                                return;
                            }
                            
                            InvokeOnReceivedMessage(StaticSafeMessageSAEA.ts_receiveBuffer, 2, firstMessage_length);
                            return;
                        }
                        else if (messageLength < YieldLength - 18)
                        {
                            Span<byte> nonce = stackalloc byte[12];
                            try
                            {
                                _remote.Increment(nonce);
                            }
                            catch (OverflowException)
                            {
                                _sendLock.Exit();
                                Close();
                                return;
                            }

                            if (StaticSafeMessageSAEA.ts_receiveBuffer is null)
                            {
                                StaticSafeMessageSAEA.ts_receiveBuffer = ArrayPool<byte>.Shared.Rent(messageLength);
                            }
                            else
                            {
                                if (StaticSafeMessageSAEA.ts_receiveBuffer.Length < messageLength)
                                {
                                    ArrayPool<byte>.Shared.Return(StaticSafeMessageSAEA.ts_receiveBuffer);
                                    StaticSafeMessageSAEA.ts_receiveBuffer = ArrayPool<byte>.Shared.Rent(messageLength);
                                }
                            }

                            try
                            {
                                _gcm.Decrypt(nonce, new Span<byte>(ReceiveBuffer, YieldOffset + 18, messageLength), new Span<byte>(ReceiveBuffer, YieldOffset + 2, 16), StaticSafeMessageSAEA.ts_receiveBuffer.AsSpan(0, messageLength));
                            }
                            catch (AuthenticationTagMismatchException)
                            {
                                _sendLock.Exit();
                                Close();
                                Conditional.PrintWarning("解密验证不匹配，通信可能被篡改，链接已被强制断开");
                                return;
                            }
                            //============================
                            YieldOffset += (messageLength + 18);
                            YieldLength -= (messageLength +18);
                            _sendLock.Exit();
                            _receiveBuffer_length = messageLength;
                           
                            var firstMessage_length = Unsafe.ReadUnaligned<short>(ref StaticSafeMessageSAEA.ts_receiveBuffer[0]);

                            if (firstMessage_length <= messageLength - 2)
                            {
                                if (firstMessage_length <= 0)
                                {
                                    Close();
                                    return;
                                }
                                _receiveBuffer_index = firstMessage_length + 2;
                            }
                            else
                            {
                                Close();
                                return;
                            }
                            InvokeOnReceivedMessage(StaticSafeMessageSAEA.ts_receiveBuffer, 2, firstMessage_length);
                            return;
                        }
                        else
                        {
                            if (_sendIndex > 0)
                            {
                                _undefineState = UndefineState.Continue;
                        
                                int sendIndex = _sendIndex;
                                _sendIndex = 0;
                                SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                                    _sendLock.Exit();
                                    OnDisconnected();
                                    return;
                                }
                                catch (Exception e)
                                {
                                    _sendLock.Exit();
                                    Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                                    Disconnect();
                                    return;
                                }
                                _sendLock.Exit();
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
                            else
                            {
                                _sendLock.Exit();
                                Continue(YieldOffset, YieldLength);
                            }
                            return;
                        }


                    }
                }
            }


            #region Undefine
            void ContinueYieldData()
            {
           
                new Span<byte>(_yieldData, 0, _yieldData_Length).CopyTo(ReceiveBuffer.AsSpan());

                ArrayPool<byte>.Shared.Return(_yieldData!);

                _yieldData = null;
                _receivedLength = _yieldData_Length;
                SetBuffer(ReceiveBuffer, _yieldData_Length, ReceiveBuffer.Length - _yieldData_Length);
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

            void NextReceivedMessage()
            {
              
                if (_receiveBuffer_index == _receiveBuffer_length)
                {
                       _sendLock.Enter();
                    //当前接收的消息已处理完毕

                    if (_receiveMSGs.Count == 0)
                    {
                        //========数据都已处理完
                   
                        if (_sendIndex > 0)
                        {
                            int sendIndex = _sendIndex;
                            _sendIndex = 0;
                            if (_yieldData is null)
                            {
                                if (YieldLength > 0)
                                {
                                    _sendLock.Exit();
                                    InvokeOnReceived();
                                    return;
                                }
                                else if (YieldLength == 0)
                                {
                                    SetBuffer(ReceiveBuffer,0,sendIndex);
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
                                        _sendLock.Exit();
                                        OnDisconnected();
                                        return;
                                    }
                                    catch (Exception e)
                                    {
                                        _sendLock.Exit();
                                        Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                                        Disconnect();
                                        return;
                                    }
                                    _sendLock.Exit();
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
                                    return;
                                }
                                else
                                {
                                    _sendLock.Exit();
                                    throw new NotImplementedException($"开始执行下一个消息时，遇到未定义事件：{YieldLength}(yieldLength)");
                                }
                             
                            }
                            else
                            {
                                _undefineState = UndefineState.ContinueYieldData;
                                SetBuffer(ReceiveBuffer, 0, sendIndex);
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
                                    _sendLock.Exit();
                                    OnDisconnected();
                                    return;
                                }
                                catch (Exception e)
                                {
                                    _sendLock.Exit();
                                    Conditional.PrintWarning($"在接收请求后，响应异常：{e}");
                                    Disconnect();
                                    return;
                                }
                                _sendLock.Exit();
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
                            return;
                        }
                        else
                        {
                            _sendLock.Exit();
                            if (_yieldData is null)
                            {
                                
                                if (YieldLength==0) Return();
                                else InvokeOnReceived();
                            }
                            else
                            {
                                _undefineState = UndefineState.ContinueYieldData;
                                ContinueYieldData();
                                return;
                            }
                        }
                    
                        return;
                    }
                    else
                    {
                        var msg = _receiveMSGs.Dequeue();
                        _sendLock.Exit();
                        if (msg.State == MSGState.Single)
                        {
                            _receiveBuffer = msg.Raw;
                            _receiveBuffer_length = msg.Length;
                            _receiveBuffer_index = msg.Length;
                            InvokeOnReceivedMessage(msg.Raw, 0, msg.Length);
                            return;
                        }
                        else
                        {
                            _receiveBuffer = msg.Raw;
                            _receiveBuffer_length = msg.Length;
                            int firstlength = Unsafe.ReadUnaligned<short>(ref msg.Raw[0]);
                            _receiveBuffer_index = 2 + firstlength;
                            InvokeOnReceivedMessage(msg.Raw, 2, firstlength);
                            return;
                        }
                    }
                }
                else
                {

                    byte[] receiveBuffer = _receiveBuffer ?? StaticSafeMessageSAEA.ts_receiveBuffer!;


                    int messageLength = Unsafe.ReadUnaligned<short>(ref receiveBuffer[_receiveBuffer_index]);

                    _receiveBuffer_index += (2 + messageLength);
                    InvokeOnReceivedMessage(receiveBuffer, _receiveBuffer_index - messageLength, messageLength);
                    return;
                }
            }

            protected sealed override void OnUndefine()
            {
                switch (_undefineState)
                {
                    case UndefineState.Continue: Continue(YieldOffset, YieldLength); break;
                    case UndefineState.ContinueYieldData:
                        {
                            ContinueYieldData();
                            break;
                        }
                    case UndefineState.ReturnSendBuffer:
                        {
                      
                            ReturnSendBuffer();
                            break;
                        }
                    case UndefineState.NextReceivedMessage:
                        {
                            NextReceivedMessage();
                            break;
                        }
                    case UndefineState.DisposeSendBufferAndNextReceivedMessage:
                        {
                            SendBuffer_Dispose();
                            NextReceivedMessage();
                            break;
                        }
                    case UndefineState.DisposeSendBufferAndOverEmpty:
                        {
                            SendBuffer_Dispose();
                            OverEmpty();
                            break;
                        }
                    case UndefineState.UndefineAfterOtherSend:
                        {
                            ArrayPool<byte>.Shared.Return(Buffer!);
                            _undefineState = _state_undefineAfterOtherSend;
                            OnUndefine();
                            break;
                        }
                    case UndefineState.OverSendBuffer:
                        {
                            OverSendBuffer();
                            break;
                        }
                    case UndefineState.Disconnect:
                        {
                            try
                            {
                                Socket.Shutdown(SocketShutdown.Both);
                            }
                            catch (ObjectDisposedException)
                            {
                                UserToken = null;
                                OnDisconnected();
                                return;
                            }
                            Disconnect();
                            break;
                        }
                    case UndefineState.OverEmpty:
                        {
                            OverEmpty();
                            break;
                        }
                    default:
                        {
                            throw new NotImplementedException("UndefineReturn 回调遇到未定义事件");
                        }
                        
                }
            }
            #endregion
            void InvokeOnReceivedMessage(byte[]data,int index,int length)
            {
                if (_currentDepth++ > MAXDEPTH)
                {
                    _currentDepth = 0;
                    if (_receiveBuffer is null)
                    {
                        _receiveBuffer = StaticSafeMessageSAEA.ts_receiveBuffer;
                        StaticSafeMessageSAEA.ts_receiveBuffer = null;
                    }
                    ThreadPool.QueueUserWorkItem(_ => OnReceiveMessage(new(new Span<byte>(data,  index, length))));
                    Conditional.PrintWarning($"超出调用深度，OnReceivedMessage已转为异步执行");
                }
                else
                {
                    OnReceiveMessage(new(new Span<byte>(data, index, length)));
                }
            }
          
            /// <summary>
            /// 查看属性ReveivedMessage，以获取当前信息
            /// </summary>
            protected abstract void OnReceiveMessage(ReceivedMessage receivedMessage);
            /// <summary>
            /// 通道已完成加密时发生
            /// </summary>
            /// <param name="receivedMessage"></param>
            protected abstract void OnSafe(SafeMessageConsole console);

          

            protected override void OnDisconnected()
            {
                lock (_sendLock)
                {
                    _flag++;
                    _gcm?.Dispose();
                    _gcm = null;
                    _sendIndex = 0;
                    if (_sendBuffer is not null)
                    {
                        ArrayPool<byte>.Shared.Return(_sendBuffer);
                        _sendBuffer = null;
                    }
                    while (_receiveMSGs.TryDequeue(out var msg))
                    {
                        ArrayPool<byte>.Shared.Return(msg.Raw);
                    }
                    if (_yieldData is not null)
                    {
                        ArrayPool<byte>.Shared.Return(_yieldData);
                        _yieldData = null;
                    }
                    if (_receiveBuffer is not null)
                    {
                        ArrayPool<byte>.Shared.Return(_receiveBuffer);
                        _receiveBuffer = null;
                    }
                }
            }
            protected internal override void Reset()
            {
                _remote.Reset();
                _self.Reset();
                _sendIndex = 0;
                YieldLength = 0;
                base.Reset();
            }


        }
    }
}
