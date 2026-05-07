using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;
using System.Text;

namespace YSJ.Net
{
    public partial class TCPListener<TTCPSAEA>
    {
        static readonly ConcurrentQueue<TTCPSAEA> s_TPool = [];
        static volatile int s_TPool_Count;
#pragma warning disable CS8618 // 在退出构造函数时，不可为 null 的字段必须包含非 null 值。请考虑添加 "required" 修饰符或声明为可为 null。
        static SemaphoreSlim s_semaphore;
#pragma warning restore CS8618 // 在退出构造函数时，不可为 null 的字段必须包含非 null 值。请考虑添加 "required" 修饰符或声明为可为 null。
        public static int PoolLength { get; set; } = 30;
        public static int BufferSize { get; private set; }

        public static void Init(int maxConnections, int bufferSize)
        {
            if (s_semaphore is not null) throw new InvalidOperationException($"{typeof(TCPListener<TTCPSAEA>)}重复初始化");
            s_semaphore = new SemaphoreSlim(maxConnections);
            BufferSize = bufferSize;
        }

        static async Task<TTCPSAEA> Get()
        {
            await s_semaphore.WaitAsync();
            if (s_TPool.TryDequeue(out TTCPSAEA? result))
            {
                Interlocked.Decrement(ref s_TPool_Count);
            }
            else
            {
                result = new() { UserToken = TCPSAEA.NewSocket(), DisconnectReuseSocket = true };
            }
            result.ReceiveBuffer = ArrayPool<byte>.Shared.Rent(BufferSize);
            return result;
        }
        public static void Return(TTCPSAEA RS)
        {
            s_semaphore.Release();
            ArrayPool<byte>.Shared.Return(RS.ReceiveBuffer);
            RS.ReceiveBuffer = null;
            if (s_TPool_Count < PoolLength)
            {
                Interlocked.Increment(ref s_TPool_Count);
                RS.Reset();
                s_TPool.Enqueue(RS);
                Conditional.PrintDebug("TCPSAEA已复用");
            }
            else
            {
                RS.Dispose();
                Conditional.PrintDebug("TCPSAEA池已达上限，无法复用已释放");
            }
        }

       
    }
}
