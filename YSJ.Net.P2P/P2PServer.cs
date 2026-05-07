using System;
using System.Collections.Generic;
using System.Data.SqlTypes;
using System.Net;
using System.Security.Cryptography;
using System.Text;


namespace YSJ.Net.P2P
{
    public static partial class P2PServer
    {
        /// <summary>
        /// 只能调用一次
        /// </summary>
        /// <param name="maxConnections"></param>
        /// <param name="key"></param>
        public static void Init(int maxConnections, KeyInfo key)
        {
          

            TCPListener<P2PSLinker>.Init(maxConnections, 1024);
            P2PSLinker.Init(key);

            TCPListener<P2PSLink>.Init(maxConnections, 1024);
            P2PSLink.Init(key);
        }

        static  TCPListener<P2PSLinker>? s_listener;
        static TCPListener<P2PSLink>? s_readyListener;
        public static bool IsRunning => s_listener is not null;
    
        public static void Open(IPAddress address,int port_client,int port_link)
        {
            if (s_listener is null)
            {
                s_listener = new(new IPEndPoint(address,port_client),Environment.ProcessorCount);

                s_listener.Open(100);

                s_readyListener = new(new IPEndPoint(address, port_link), Environment.ProcessorCount);

                s_readyListener.Open(100);
            }
        }
        public static void Close()
        {
            if (s_listener is not null)
            {
                s_readyListener?.Dispose();
                s_listener.Dispose();
                s_listener = null;

            }
        }
        public static void ClearOldKey()
        {
            P2PSLinker.ClearOldKey();
            P2PSLink.ClearOldKey();
        }
        public static (string,DateTime)? GetCurrentPublicKey()
        {
            var keyinfo = P2PSLinker.CurrentKey;
            if (keyinfo is null) return null;
            var rsa = RSA.Create();
            rsa.ImportRSAPublicKey(keyinfo.Public,out _);
            return (rsa.ExportRSAPublicKeyPem(), keyinfo.Expiration);
        }
        public static (string,DateTime)? GetNextPublicKey()
        {
            var keyinfo = P2PSLinker.NextKey;
            if (keyinfo is null) return null;
            var rsa = RSA.Create();
            rsa.ImportRSAPublicKey(keyinfo.Public, out _);
            return (rsa.ExportRSAPublicKeyPem(),keyinfo.Expiration);
        }
        public static string? GetOldPublicKey()
        {
            var keyinfo = P2PSLinker.OldKeyInfo;
            if (keyinfo is null) return null;
            var rsa = RSA.Create();
            rsa.ImportRSAPublicKey(keyinfo.Public, out _);
            return rsa.ExportRSAPublicKeyPem();
        }
        public static void SetNextKey(KeyInfo key)
        {
            P2PSLinker.NextKey = key;
            P2PSLink.NextKey = key;
        }
        public static void UpdateKey(KeyInfo key,bool isRetainOldKey)
        {
            P2PSLinker.NextKey = key;
            P2PSLink.NextKey = key;
            P2PSLinker.MakeExpire(isRetainOldKey);
            P2PSLink.MakeExpire(isRetainOldKey);
        }
    }
}
