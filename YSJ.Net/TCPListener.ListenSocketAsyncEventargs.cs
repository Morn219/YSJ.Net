using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;

namespace YSJ.Net
{
    public partial class TCPListener<TTCPSAEA>
    {
        class ListenSocketAsyncEventargs(TCPListener<TTCPSAEA> listener) : SocketAsyncEventArgs
        {
            TTCPSAEA User
            {
#pragma warning disable CS8603 // 可能返回 null 引用。
                get => Unsafe.As<TTCPSAEA>(UserToken);
#pragma warning restore CS8603 // 可能返回 null 引用。
                set
                {
                    UserToken = value;
                }
            }


            protected override void OnCompleted(SocketAsyncEventArgs e)
            {
                if (e.LastOperation == SocketAsyncOperation.Accept)
                {
                    while (true)
                    {
                        if (SocketError == SocketError.Success)
                        {
                            User.OnConnected();
                            StartAccept();
                            return;
                        }
                        else
                        {
                            if (SocketError == SocketError.OperationAborted)
                            {
                                Return(User);
                                listener.OnExceptionNum_Increment();
                                return;
                            }
                            else
                            {
                                //=======无效链接处理过程
                                try
                                {
#pragma warning disable CS8602 // 解引用可能出现空引用。
                                    if (AcceptSocket.DisconnectAsync(this))
                                    {
                                        return;
                                    }
                                    else ProcessDisconnect();
#pragma warning restore CS8602 // 解引用可能出现空引用。
                                }
                                catch (Exception ee)
                                {
#pragma warning disable CS8602 // 解引用可能出现空引用。
                                    AcceptSocket.Close();
#pragma warning restore CS8602 // 解引用可能出现空引用。
                                    AcceptSocket = TCPSAEA.NewSocket();
                                    User.UserToken = AcceptSocket;
                                    Conditional.PrintWarning($"监听到了一个无效链接，重用套接字异常，异常：{ee}");
                                }

                                try
                                {
                                    if (listener.AcceptAsync(this)) return;
                                    else continue;
                                }
                                catch (Exception)
                                {
                                    Return(User);
                                    listener.OnExceptionNum_Increment();
                                    return;
                                }
                            }
                        }
                    }
                }
                else
                {
                    ProcessDisconnect();
                    StartAccept();
                }
            }




            void ProcessDisconnect()
            {
                if (SocketError != SocketError.Success)
                {
#pragma warning disable CS8602 // 解引用可能出现空引用。
                    AcceptSocket.Close();
#pragma warning restore CS8602 // 解引用可能出现空引用。
                    AcceptSocket =TCPSAEA.NewSocket();
                    User.UserToken = AcceptSocket;
                    Conditional.PrintWarning($"监听到了一个无效链接，重用套接字失败，失败原因：{SocketError}");
                }
                else
                {
                    Conditional.PrintDebug("监听到了一个无效链接，重用套接字成功");
                }
            }

            public async void StartAccept()
            {
                var rawSEAE = await Get();
                User = rawSEAE;
                AcceptSocket = rawSEAE.Socket;
                while (true)
                {
                    try
                    {
                        if (listener.AcceptAsync(this)) return;
                    }
                    catch (Exception)
                    {
                        Return(rawSEAE);
                        listener.OnExceptionNum_Increment();
                        return;
                    }
                    //=======同步完成

                    if (SocketError == SocketError.Success)
                    {
                        rawSEAE.OnConnected();
                    }
                    else
                    {
                        //监听器已关闭
                        if (SocketError == SocketError.OperationAborted)
                        { 
                            Return(rawSEAE);
                            listener.OnExceptionNum_Increment();
                            return;
                        }
                        else
                        {
                            //=======无效链接处理过程
                            try
                            {
                                if (AcceptSocket.DisconnectAsync(this))
                                {
                                    return;
                                }
                                else ProcessDisconnect();
                            }
                            catch (Exception e)
                            {
                                AcceptSocket.Close();
                                AcceptSocket = TCPSAEA.NewSocket();
                                User.UserToken = AcceptSocket;
                                Conditional.PrintWarning($"监听到了一个无效链接，重用套接字异常，异常：{e}");
                            }
                            continue;
                        }
                    }

                    rawSEAE = await Get();
                    User = rawSEAE;
                    AcceptSocket = rawSEAE.Socket;
                }
            }
            
          
        }
    }
}
