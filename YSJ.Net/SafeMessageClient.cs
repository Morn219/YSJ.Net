
using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Data.SqlTypes;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;


namespace YSJ.Net
{
    /// <summary>
    /// 线程安全
    /// </summary>
    /// <param name="ReceiveBufferSize">不能低于527字节</param>
    public abstract class SafeMessageClient(PublicInfo publicInfo, int ReceiveBufferSize) : IDisposable
    {
        interface INonce
        {
            void Increment(Span<byte> buffer);
        }
        class ClientNonce : INonce
        {
            Nonce12_One nonce = new();

            public void Increment(Span<byte> buffer)
            {
                nonce.Increment(buffer);
            }
        }
        class ClientReverseNonce : INonce
        {
            ReverseNonce12_One nonce = new();

            public void Increment(Span<byte> buffer)
            {
                nonce.Increment(buffer);
            }
        }
        class ServerNonce : INonce
        {
            Nonce12_Two nonce = new();

            public void Increment(Span<byte> buffer)
            {
                nonce.Increment(buffer);
            }
        }
        class ServerReverseNonce : INonce
        {
            ReverseNonce12_Two nonce = new();

            public void Increment(Span<byte> buffer)
            {
                nonce.Increment(buffer);
            }
        }
        Socket? _socket;
        public Socket? Socket => _socket;
        readonly byte[] _receiveBuffer = new byte[ReceiveBufferSize];
        int _index, _length;
        AesGcm? _gcm;
        INonce? _self;
        INonce? _remote;
        PublicInfo _publicInfo = publicInfo;
        readonly Lock locker = new();
        /// <summary>
        /// 对端和已端的字节序是否相反
        /// </summary>
        public bool IsInverseEdian { get; private set; }
        int _isDisposed;
        public event Action? Closed;
        public event Action<string>? UpdatedPublicKey;
        /// <summary>
        /// 切勿重复调用
        /// </summary>
        /// <param name="endPoint"></param>
        /// <returns></returns>
        public async Task ConnectAsync(EndPoint endPoint)
        {
            var publicInfo = _publicInfo;
            using var ecd = ECDiffieHellman.Create(GlobalExtension.s_curve);
            using var rsa = RSA.Create();
            Socket socket = new(endPoint.AddressFamily,SocketType.Stream, ProtocolType.Tcp);

            await socket.ConnectAsync(endPoint);
            rsa.ImportRSAPublicKey(publicInfo.Key, out _);
            // ==============================================
A:
         publicInfo.Hash.AsSpan().CopyTo(_receiveBuffer.AsSpan());
            Span<byte> hellmanKey = stackalloc byte[64];
            ecd.PublicKey.ToByteSpan_256(hellmanKey);
            int enLength = rsa.Encrypt(hellmanKey, _receiveBuffer.AsSpan()[16..], RSAEncryptionPadding.OaepSHA256);


            await socket.SendAsync(_receiveBuffer.AsMemory(0, enLength + 16));

            int length = await socket.ReceiveAsync(_receiveBuffer);
            if (length == 0)
            {
                socket.Close();
                SafeMessageException.ThrowNoConnect();
            }
            int flag = _receiveBuffer[0];
            if (flag == 3 || flag == 2)
            {
                while (length < 65)
                {
                   int temcount= await socket.ReceiveAsync(_receiveBuffer.AsMemory()[length..65]);

                    if (temcount == 0)
                    {
                        socket.Close();
                        SafeMessageException.ThrowNoConnect();
                        return;
                    }
                    length += temcount;
                }

                _gcm = new(ecd.DeriveKeyFromHash(ECDiffieHellman.ToPublicKey256(_receiveBuffer.AsSpan()[1..65]), HashAlgorithmName.SHA256), 16);
                if (BitConverter.IsLittleEndian)
                {
                    IsInverseEdian = (flag != 3);
                }
                else
                {
                    IsInverseEdian = (flag == 3);
                }

            }
            else if (flag == 0 || flag == 1)
            {
                while (length < 527)
                {
                    int temcount= await socket.ReceiveAsync(_receiveBuffer.AsMemory()[length..]);
                    if (temcount==0)
                    {
                        socket.Close();
                        SafeMessageException.ThrowNoConnect();
                        return;
                    }
                    length += temcount;
                    
                }
                if (length != 527) SafeMessageException.ThrowUndefine();
                if (rsa.VerifyData(_receiveBuffer.AsSpan()[257..527], _receiveBuffer.AsSpan()[1..257], HashAlgorithmName.SHA256, RSASignaturePadding.Pss))
                {
                  
                    _publicInfo = new(_receiveBuffer[257..527]);
                    publicInfo = _publicInfo;

                    rsa.ImportRSAPublicKey(_receiveBuffer.AsSpan()[257..527],out _);
                    OnUpdatePublicKey(rsa.ExportRSAPublicKeyPem());
                    goto A;
                }
                else SafeMessageException.ThrowUndefine();
            }
            else
            {
                SafeMessageException.ThrowUndefine();
            }
            if (IsInverseEdian)
            {
                _self = new ClientReverseNonce();
                _remote = new ServerReverseNonce();
            }
            else
            {
                _self = new ClientNonce();
                _remote = new ServerNonce();
            }

            _socket = socket;
            StartReceive();
        }
        async void StartReceive()
        {
            int length;
            byte[] nonce = new byte[12];

            while (true)
            {
                try
                {
                    if (_index > 0 && _length > 0)
                    {
                        _receiveBuffer.AsSpan(_index, _length).CopyTo(_receiveBuffer);
                        _index = 0;
                    }

                    
                    length = await _socket!.ReceiveAsync(_receiveBuffer.AsMemory()[_length..]);


                    if (length == 0)
                    {
                        Dispose(false);
                        return;
                    }
                }
                catch (Exception )
                {
                    Dispose(false);
                    return;
                }
                _length += length;
                _index = 0;
                while (true)
                {
                    if (_length <= 18) break;
                   short msgLengthFlag = Unsafe.ReadUnaligned<short>(ref _receiveBuffer[_index]);
                    if (IsInverseEdian) msgLengthFlag = BinaryPrimitives.ReverseEndianness(msgLengthFlag);
                    int msgLength;

                    if (msgLengthFlag > 0) msgLength = msgLengthFlag;
                    else if (msgLengthFlag < 0) msgLength = -msgLengthFlag;
                    else
                    {
                        
                        Dispose(false);
                        return;
                    }
                    if (msgLength + 18 > _receiveBuffer.Length)
                    {
                        Dispose(false);
                        return;
                    }
                    if (msgLength > (_length - 18)) break;
                    var owner = MemoryPool<byte>.Shared.Rent(msgLength);
                    try
                    {
#pragma warning disable CS8602 // 解引用可能出现空引用。
                        _remote.Increment(nonce);
                        _gcm.Decrypt(nonce, _receiveBuffer.AsSpan(_index + 18, msgLength), _receiveBuffer.AsSpan(_index + 2, 16), owner.Memory.Span[..msgLength]);
#pragma warning restore CS8602 // 解引用可能出现空引用。
                    }
                    catch (Exception)
                    {
                        owner.Dispose();
                        Dispose(false);
                        return;
                    }
                    if (msgLengthFlag > 0)
                    {
                        try
                        {
                            await OnReceiveMessage(owner.Memory[..msgLength]);
                        }
                        catch (Exception) 
                        {
                            owner.Dispose();
                            Dispose(false);
                            return;
                        }
                    }
                    else
                    {
                        int a_index = 0;
                        int a_length = msgLength;
                        while (true)
                        {
                            if (a_length <= 2)
                            {
                                owner.Dispose();
                                Dispose(false);
                                return;
                            }
                            short a_msgLength = Unsafe.ReadUnaligned<short>(ref owner.Memory.Span[a_index]);
                            if (IsInverseEdian) a_msgLength = BinaryPrimitives.ReverseEndianness(a_msgLength);
                            if (a_msgLength <= 0 || a_msgLength > a_length - 2)
                            {
                                owner.Dispose();
                                Dispose();
                                return;
                            }



                            await OnReceiveMessage(owner.Memory.Slice(a_index + 2, a_msgLength));
                            a_index += (2 + a_msgLength);
                            a_length -= (2 + a_msgLength);
                            if (a_length == 0)
                            {
                                break;
                            }
                        }
                    }
                    owner.Dispose();
                    _index += (18 + msgLength);
                    _length -= (18 + msgLength);
                    continue;
                }
            }
        }

     
        [MemberNotNull(nameof(_socket), nameof(_gcm), nameof(_self))]
        void PrepareSend()
#pragma warning disable CS8774 // 退出时，成员必须具有非 null 值。
        {
            if (_socket is null) SafeMessageException.ThrowNoGcm();
        }
#pragma warning restore CS8774 // 退出时，成员必须具有非 null 值。
        public async Task SendMessageAsync(Memory<byte> message)
        {
            try
            {
                PrepareSend();
                Span<byte> nonce = stackalloc byte[12];

                ValueTask<int> a;
                using var owner = MemoryPool<byte>.Shared.Rent(message.Length + 18);
                lock (locker)
                {
                    _self.Increment(nonce);
                    _gcm.Encrypt(nonce, message.Span, owner.Memory.Span[18..(18 + message.Length)], owner.Memory.Span[2..18]);
                    short length = IsInverseEdian ? BinaryPrimitives.ReverseEndianness((short)message.Length) : (short)message.Length;
                    Unsafe.WriteUnaligned(ref owner.Memory.Span[0], length);
                    a = _socket.SendAsync(owner.Memory[..(message.Length + 18)]);

                }
                await a;
            }
            catch (Exception) { }
     
        }

        public async Task SendMessagesAsync(params IEnumerable<Memory<byte>> messages)
        {
            try
            {
                PrepareSend();
                Span<byte> nonce = stackalloc byte[12];

                int totalLength = 0;
                foreach (var i in messages) totalLength += (i.Length + 2);
                using var owner = MemoryPool<byte>.Shared.Rent(totalLength);
                using var owner1 = MemoryPool<byte>.Shared.Rent(totalLength + 18);
                int index = 0;
                foreach (var i in messages)
                {
                    i.CopyTo(owner.Memory[(index + 2)..]);
                    Unsafe.WriteUnaligned(ref owner.Memory.Span[index], IsInverseEdian ? BinaryPrimitives.ReverseEndianness((short)i.Length) : (short)i.Length);
                    index += (i.Length + 2);
                }

                ValueTask<int> a;
                lock (locker)
                {
                    _self.Increment(nonce);

                    _gcm.Encrypt(nonce, owner.Memory.Span[..totalLength], owner1.Memory.Span[18..(18 + totalLength)], owner1.Memory.Span[2..18]);
                    short flag = IsInverseEdian ? BinaryPrimitives.ReverseEndianness((short)(-totalLength)) : (short)(-totalLength);
                    Unsafe.WriteUnaligned(ref owner1.Memory.Span[0], flag);
                    a = _socket.SendAsync(owner1.Memory[..(totalLength + 18)]);

                }
                await a;

            }
            catch (Exception) { }
        }

      
        protected abstract Task OnReceiveMessage(Memory<byte> message);
        protected virtual void OnClosed()
        {
            Closed?.Invoke();
        }
        protected virtual void OnUpdatePublicKey(string newPublicPem)
        {
            UpdatedPublicKey?.Invoke(newPublicPem);
        }

        public void Dispose()
        {
           
            Dispose(true);
        }
        void DisposeResource()
        { 
             if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) == 1) return;
            _socket?.Dispose();
            _gcm?.Dispose();
            OnClosed();
        }
        protected virtual void Dispose(bool isActive)
        {

            if (isActive)
            {
                Socket? s = _socket;
                if (s is null) return;
                try
                {
                    s.Shutdown(SocketShutdown.Send);
                }
                catch (Exception)
                {
                    DisposeResource();
                }
            }
            else
            {
                DisposeResource();
            }
            
      
        }
    }
    public class PublicInfo
    {
        public byte[] Key { get; }
        public byte[] Hash { get; }
        public PublicInfo(string publicPem)
        {
            using var rsa = RSA.Create();

            // 从 XML 字符串导入公钥
            rsa.ImportFromPem(publicPem);
         
            // 验证是否成功导入公钥（不含私钥）
            RSAParameters pubKey = rsa.ExportParameters(false);
            if (pubKey.Modulus == null || pubKey.Exponent == null)
            {
                throw new CryptographicException("无效的 XML 公钥格式");
            }
            Key = rsa.ExportRSAPublicKey();
            Hash = MD5.HashData(Key);
        }
        public PublicInfo(byte[] publicKey)
        {
            Key = publicKey;
            Hash = MD5.HashData(publicKey);
        }
    }
    public enum SafeMessageError
    {
        链接还未完成加密,
        链接已断开,
        链接加密次数达到上限,
        遇到未定义的加密流程,
        此链接不可信
    }
    public class SafeMessageException(SafeMessageError error) : Exception(error.ToString())
    {
        static readonly SafeMessageException s_noGcm = new(SafeMessageError.链接还未完成加密);
        static readonly SafeMessageException s_noConnect = new(SafeMessageError.链接已断开);
        static readonly SafeMessageException s_Undefine = new(SafeMessageError.遇到未定义的加密流程);
        static readonly SafeMessageException s_Unlikelihood = new(SafeMessageError.此链接不可信);
        [DoesNotReturn]
        [StackTraceHidden]
        public static void ThrowNoGcm() => throw s_noGcm;
        [DoesNotReturn]
        [StackTraceHidden]
        public static void ThrowNoConnect() => throw s_noConnect;
        [DoesNotReturn]
        [StackTraceHidden]
        public static void ThrowUndefine() => throw s_Undefine;
        [DoesNotReturn]
        [StackTraceHidden]
        public static void ThrowUnlikelihood() => throw s_Unlikelihood;

        public SafeMessageError ErrorCode { get; } = error;
    }

   

}
