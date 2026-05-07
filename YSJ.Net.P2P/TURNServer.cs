using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

namespace YSJ.Net.P2P
{
    public class TURNServer : TCPSAEA
    {
        #region 全局静态
        static readonly Dictionary<Guid, TURNServer> s_clients = [];
        static readonly Lock s_lock= new();

      

        #endregion
          
        volatile TURNServer? _other;
        int _otherFlag;
        Guid _id = Guid.Empty;
        volatile int _flag=1;
        bool _isClosed;
        bool TryGetOther(Guid id)
        {
            TURNServer? other;
            lock (s_lock)
            {
                if (s_clients.TryGetValue(id, out other))
                {
                    _otherFlag = other._flag;
                    other._otherFlag = _flag;
                    s_clients.Remove(id);

                }
                else
                {
                    s_clients.Add(id, this);
                    return false;
                }
            }
            other._other = this;
            _other = other;
            SendBuffer buffer = new(16);
            id.TryWriteBytes(buffer.Raw);

            other.Send(buffer);
            return true;
        }

        void RemoveId()
        {
            lock (s_lock)
            {
                if (s_clients.TryGetValue(_id, out var value))
                {
                    if (value == this) s_clients.Remove(_id);
                }
            }
        }


        protected override void OnConnected()
        {
            Socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            Return();
        }

        protected override void OnDisconnected()
        { 
            _flag++;
            if (_other is null && _id != Guid.Empty)
            {
                RemoveId();
            }

            if (_other is not null && _other._flag == _otherFlag)
            {
                _other.Socket.Dispose();
            }
           
            TCPListener<TURNServer>.Return(this);
        }
        protected override void Reset()
        {
            _otherFlag = 0;
            _other = null;
            _id= Guid.Empty;
            _isClosed = false;
            base.Reset();
        }

        protected override void OnReceived()
        {
            if (_other is null)
            {
                if (_id != Guid.Empty)
                {
                    RemoveId();
                    Close();
                    return;
                }

                if (YieldLength == 16)
                {
                    _id = new Guid(ReceiveBuffer.AsSpan(YieldOffset, YieldLength));
                    if (_id == Guid.Empty)
                    {
                        Close();
                        return;
                    }
                    if (TryGetOther(_id))
                    {
                        Return(YieldOffset, YieldLength);
                        return;
                    }
                    else
                    {
                        Return();
                        return;
                    }
                }
                else if (YieldLength < 16)
                {
                    Continue(YieldOffset, YieldLength);
                    return;
                }
            }
            else
            {
                if (_isClosed)
                {
                    Return();
                    return;
                }
                if (_other._flag != _otherFlag)
                {
                    _isClosed = true;
                    Over();
                    return;
                }
                Return(_other.Socket, YieldOffset, YieldLength);
                return;
            }

        }
    }
}
