using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace YSJ.Net.P2P
{



    /// <summary>
    /// 
    /// </summary>
    /// <param name="stream">生命周期由p2p掌控</param>
    public abstract class P2PClient(IP2PStream stream):IDisposable
    {
        public const int BUFFERSIZE= short.MaxValue;

        volatile int _isDisposed;
        public bool IsDispoed => _isDisposed == 1;
        AesGcm? _gcm;
        INonce? _self;
        INonce? _remote;
        readonly byte[] _receiveBuffer = new byte[short.MaxValue+18];
        int _index, _length;
        readonly Lock locker = new();
        
        public event Action? Closed;
        /// <summary>
        /// 
        /// </summary>
        /// <param name="otherecd">必须具备私钥且曲线必须为nistP256 ，可使用GlobalExtension.s_curve创建</param>
        /// <returns></returns>
        public async Task InitAsync(ECDsa selfecd,ECDsa otherecd)
        {
            if (_gcm is not null) return;
            using var ecdh = ECDiffieHellman.Create(GlobalExtension.s_curve);
            using var owner = MemoryPool<byte>.Shared.Rent(64+64);
      
            ecdh.PublicKey.ToByteSpan_256(owner.Memory.Span[64..128]);
            selfecd.SignData(owner.Memory.Span[64..128], owner.Memory.Span[..64], HashAlgorithmName.SHA256);
            await stream.WriteAsync(owner.Memory[..128]);
            using var owner_r = MemoryPool<byte>.Shared.Rent(64 + 64); 
           
            int count = 0;
            while (count < 128)
            {
                int tencount= await stream.ReadAsync(owner_r.Memory[count..]);
                count += tencount;
                if (count > 128||tencount==0)
                {
                    Dispose();
                    SafeMessageException.ThrowUndefine();
                    return;
                }
            }

            if (!otherecd.VerifyData(owner_r.Memory.Span[64..128], owner_r.Memory.Span[..64], HashAlgorithmName.SHA256))
            {
                Dispose();
                SafeMessageException.ThrowUnlikelihood();
                return;
            }
            var key=ecdh.DeriveKeyFromHash(ECDiffieHellman.ToPublicKey256(owner_r.Memory.Span[64..128]), HashAlgorithmName.SHA256);

         
            for (int i = 0; i < 128; i += 8)
            {
                ulong self=BinaryPrimitives.ReadUInt64LittleEndian(owner.Memory.Span[i..]);
                ulong remote = BinaryPrimitives.ReadUInt64LittleEndian(owner_r.Memory.Span[i..]);
                if (self > remote)
                {
                    _self = new Nonce12_One();
                    _remote = new Nonce12_Two();
                }
                else if (self < remote)
                {
                    _self = new Nonce12_Two();
                    _remote = new Nonce12_One();
                }
                else
                {
                    continue;
                }
                break;
            }
            if (_self is null)
            {
                await InitAsync(selfecd,otherecd);
                return;
            }
            _gcm = new(key, 16);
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


                    length = await stream!.ReadAsync(_receiveBuffer.AsMemory()[_length..]);


                    if (length == 0)
                    {
                        Dispose(false);
                        return;
                    }
                }
                catch (Exception)
                {
                    Dispose(false);
                    return;
                }
                _length += length;
                _index = 0;
                while (true)
                {
                    if (_length <= 18) break;
                    short msgLengthFlag = BinaryPrimitives.ReadInt16LittleEndian(_receiveBuffer.AsSpan(_index,2));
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

                        await OnReceiveMessage(owner.Memory[..msgLength]);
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
                            short a_msgLength = BinaryPrimitives.ReadInt16LittleEndian(owner.Memory.Span.Slice(a_index, 2));
                            if (a_msgLength <= 0 || a_msgLength > a_length - 2)
                            {
                                owner.Dispose();
                                Dispose(false);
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


        [MemberNotNull(nameof(_gcm), nameof(_self), nameof(_remote))]
#pragma warning disable CS8774 // 退出时，成员必须具有非 null 值。
        void PrepareSend()
        {
            if (_gcm is null) SafeMessageException.ThrowNoGcm();
        }
#pragma warning restore CS8774 // 退出时，成员必须具有非 null 值。
        /// <summary>
        /// 
        /// </summary>
        /// <param name="message">message.length<=short.max</param>
        /// <returns></returns>
        public async Task SendMessageAsync(Memory<byte> message)
        {
            PrepareSend();
            Span<byte> nonce = stackalloc byte[12];

            Task a;
            using var owner = MemoryPool<byte>.Shared.Rent(message.Length + 18);
            lock (locker)
            {
                _self.Increment(nonce);
                _gcm.Encrypt(nonce, message.Span, owner.Memory.Span[18..(18 + message.Length)], owner.Memory.Span[2..18]);

                BinaryPrimitives.WriteInt16LittleEndian(owner.Memory.Span, (short)message.Length);
                a = stream.WriteAsync(owner.Memory[..(message.Length + 18)]);
            }
            await a;
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="messages">messages.Totallength<=short.max</param>
        /// <returns></returns>
        public async Task SendMessagesAsync(params IEnumerable<Memory<byte>> messages)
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
                BinaryPrimitives.WriteInt16LittleEndian(owner.Memory.Span[index..], (short)i.Length);
                index += (i.Length + 2);
            }

            Task a;
            lock (locker)
            {
                _self.Increment(nonce);
                _gcm.Encrypt(nonce, owner.Memory.Span[..totalLength], owner1.Memory.Span[18..(18 + totalLength)], owner1.Memory.Span[2..18]);
                BinaryPrimitives.WriteInt16LittleEndian(owner1.Memory.Span, (short)(-totalLength));
                a = stream.WriteAsync(owner1.Memory[..(totalLength + 18)]);
            }
            await a;
        }

        protected abstract Task OnReceiveMessage(Memory<byte>data);

        protected virtual void OnClosed()
        {
            Closed?.Invoke();
        }

        protected void Dispose(bool isActive)
        {
            stream.Dispose(isActive);
            if (!isActive)
            {
                DisposeResource();
            }
        }

        void DisposeResource()
        {
            if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) == 1) return;
            _gcm?.Dispose();
            OnClosed();
        }

        public void Dispose()
        {

            Dispose(true);
        }

    }

    interface INonce
    {
        void Increment(Span<byte> buffer);
    }
    class  Nonce12_One:INonce
    {
        ulong _l;
        int _h;
        public void Increment(Span<byte> buffer)
        {
            try
            {
                _l = checked(_l + 1);
            }
            catch (OverflowException)
            {
                _h = checked(_h + 1);
                _l = 0;
            }
            BinaryPrimitives.WriteUInt64LittleEndian(buffer, _l);
            BinaryPrimitives.WriteInt32LittleEndian(buffer[8..], _h);
        }
    }

    class Nonce12_Two:INonce
    {
        ulong _l;
        int _h;

        public Nonce12_Two()
        {
            _h = -1;
        }
        public void Increment(Span<byte> buffer)
        {
            try
            {
                _l = checked(_l + 1);
            }
            catch (OverflowException)
            {
                _h = checked(_h - 1);
                _l = 0;
            }
            BinaryPrimitives.WriteUInt64LittleEndian(buffer, _l);
            BinaryPrimitives.WriteInt32LittleEndian(buffer[8..], _h);
        }
    }
}
