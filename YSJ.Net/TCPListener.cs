using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml.Serialization;

namespace YSJ.Net
{
    //======================重用socket 需要更改监听，设置linger
    public sealed partial class TCPListener<TTCPSAEA>(EndPoint endPoint, int concurrencyNum) : Socket(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp) where TTCPSAEA : TCPSAEA, new()
    {
    
        /// <summary>
        /// 监听器资源释放时发生，Close方法和监听异常 都会导致此事件
        /// </summary>
        public event Action? OnDisposed;
        volatile int _onExceptionNum;
        readonly ListenSocketAsyncEventargs[] ses = new ListenSocketAsyncEventargs[concurrencyNum];


        void OnExceptionNum_Increment()
        {
            Conditional.PrintWarning("一个ListenSocketAsyncEventargs已关闭");
            if (Interlocked.Increment(ref _onExceptionNum) == ses.Length)
            {
                OnDisposed?.Invoke(); 
                Conditional.PrintWarning("TCP监听器已关闭");
            }
        }


        /// <summary>
        /// 开启监听器，如有要关闭请直接调用Close()
        /// 注：不支持重复开启
        /// </summary>
        /// <param name="listenBackLogLength"></param>
        /// <exception cref="InvalidOperationException"></exception>
        public void Open(int listenBackLogLength)
        {
            if (s_semaphore is null) throw new InvalidOperationException("Listener还未静态初始化，请在Open前调用listener.Init");
            SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            Bind(endPoint);
            Listen(listenBackLogLength);
     
            for (int i = 0; i < ses.Length; i++)
            {
                var a = new ListenSocketAsyncEventargs(this) { DisconnectReuseSocket = true };
                a.StartAccept();
                ses[i] = a;
            }

        }

        protected  override void Dispose(bool disposing)
        {
            if (disposing)foreach (var i in ses) i.Dispose();
            base.Dispose(disposing);
        }

    }



}
