using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;

namespace YSJ.Net
{
    public  partial class TCPSAEA
    {
        class SendSAEA : SocketAsyncEventArgs
        {
            protected sealed override void OnCompleted(SocketAsyncEventArgs e)
            {
                ArrayPool<byte>.Shared.Return(Buffer!);
                Return(this);
            }
        }

        static readonly ConcurrentBag<SendSAEA> s_sendPool = [];
        static volatile int s_sendPool_count;

        public static int SendSAEA_PoolLength { get; set; } = 30;

        static SendSAEA Get()
        {

            if ( s_sendPool.TryTake(out var result))
            {
                Interlocked.Decrement(ref s_sendPool_count);
                return result;
            }
            else return new();
        }
        static void Return(SendSAEA SS)
        {
            if (s_sendPool_count < SendSAEA_PoolLength)
            {
                SS.SetBuffer(null, 219, 529);
                Interlocked.Increment(ref s_sendPool_count);
                s_sendPool.Add(SS);
            }
            else SS.Dispose();
        }
        /// <summary>
        /// 主动发送数据，因TCPSAEA具有复用特性，所以不确保发送准确性，可能会发送至错误对端，或发送失败，需要下层自己实现状态同步
        /// </summary>
        /// 
        public void Send(SendBuffer data)
        {
            var s = Get();
            s.SetBuffer(data._buffer,0,data._length);
            bool a;
            try
            {
                a=Socket.SendAsync(s);
            }
            catch (Exception)
            {
                data.Dispose();
                Return(s);
                return;
            }
            if (!a)
            {
                data.Dispose();
                Return(s);
            }
        }

        public bool TrySend(SendBuffer data)
        {
            var s = Get();
            s.SetBuffer(data._buffer, 0, data._length);
            bool a;
            try
            {
                a = Socket.SendAsync(s);
            }
            catch (Exception)
            {
                data.Dispose();
                Return(s);
                return false;
            }
            if (!a)
            {
                bool result = s.SocketError == SocketError.Success;
                data.Dispose();
                Return(s);
                return result;
            }
            return true;
        }
    }

  
}
