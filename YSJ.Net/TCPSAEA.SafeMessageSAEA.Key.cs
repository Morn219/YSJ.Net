using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;


namespace YSJ.Net
{
    //===============密钥管理与轮换功能（全部为静态）
    /// <summary>
    /// 公钥的MD5校验值
    /// </summary>
    /// <param name="_0"></param>
    /// <param name="_1"></param>
    internal record struct PublicHash(long _0, long _1)
    {
        public static PublicHash Create(byte[]publicKey) => Unsafe.ReadUnaligned<PublicHash>(ref MD5.HashData(publicKey)[0]);
    }
    /// <summary>
    /// 密钥格式为.net框架
    /// </summary>
    /// <param name="Private">私钥 </param>
    /// <param name="Public">公钥</param>
    /// <param name="Expiration">有效截至日期</param>
    public record KeyInfo(byte[] Private, byte[] Public, DateTime Expiration);
    public partial class TCPSAEA
    {
    
        /// <summary>
        /// 注：缓冲区长度至少大于等于80，最大为32kb-1（short.maxvalue）
        /// </summary>
        /// <typeparam name="T">因SafeSAEA 密钥管理部分使用静态字段，所以需要添加泛型针对不同子类生成专属的静态字段</typeparam>
        public abstract partial class SafeMessageSAEA<T>
        {
         
            /// <summary>
            /// 此类只内部使用，基于keyinfo提取出后续用于处理加密的信息
            /// </summary>
            /// <param name="Private"></param>
            /// <param name="Public"></param>
            record Key(byte[] Private, PublicHash Public)
            {
                public static Key Create(KeyInfo keyInfo) => new(keyInfo.Private,PublicHash.Create(keyInfo.Public));
            }
     

            /// <summary>
            /// 包装当前密钥的threadstatic<T>的类型
            /// </summary>
            class Key_RSA
            {
                public readonly RSA rsa;
                public readonly PublicHash Hash;
                public Key_RSA()
                {
                    var key = s_key;
                    rsa = RSA.Create();
                    rsa.ImportRSAPrivateKey(key.Private, out _);
                    Hash = key.Public;
                }
            }
            /// <summary>
            /// 包装旧密钥的threadstatic<T>的类型
            /// </summary>
            class OldKey_RSA
            {
                public readonly RSA? rsa;
                public readonly PublicHash Hash;
                public OldKey_RSA()
                {

                    var key = OldKey;
                    if (key is not null)
                    {
                        rsa = RSA.Create();
                        rsa.ImportRSAPrivateKey(key.Private, out _);
                        Hash = key.Public;
                    }
                    else
                    {
                        rsa = null;
                    }
                }
            }


            static CancellationTokenSource? s_cancellationTokenSource;
            static bool s_isRetain;
            static bool s_isInit;
            static Key s_key;
            //用原密钥签名新密钥的值，用来发送给对端实现密钥无感更新
            static readonly byte[] s_publicRaw = new byte[1 + 256 + 270];
       
            /// <summary>
            /// 请在事件中或事件前 设置NextKey
            /// </summary>
            public static event Func<Task>? 密钥过期时发生;


             /// <summary>
            /// 获得当前密钥信息
            /// </summary>
            [DisallowNull]
            public static KeyInfo? CurrentKey
            {
                get;
                private set
                {
                    field = value;
                    s_key = Key.Create(value);
                    ThreadStatic<Key_RSA>.UpdateValue();
                }
            }
            /// <summary>
            /// 设置下一轮密钥，如果新旧密钥重复或者哈希碰撞，则会报ArgumentException异常，下一轮密钥系统使用后，NextKey会被自动重置为Null
            /// </summary>
            public static KeyInfo? NextKey
            {
                get;
                set
                {
                    if (value is null)
                    {
                        field = null;
                        return;
                    }
                    if (s_key is not null)
                    {
                        if (PublicHash.Create(value.Public) == s_key.Public) throw new ArgumentException("新旧密钥MD5哈希值重复");
                    }
                    field = value;
                }
            }
            /// <summary>
            /// 提前使当前密钥过期，如果还未设置nextkey则会导致异常
            /// </summary>
            /// <param name="isRetain"></param>
            public static void MakeExpire(bool isRetain)
            {
                s_isRetain = isRetain;
                s_cancellationTokenSource?.Cancel();
            }
            public static KeyInfo? OldKeyInfo { get;private set; }
            static Key? OldKey
            {
                get;
                set
                {
                    field = value;
                    if (value is null)
                    {
                        OldKeyInfo = null;
                    }
                    else
                    {
                        var rsa = RSA.Create();
                        rsa.ImportRSAPrivateKey(value.Private,out _);
                        OldKeyInfo = new(rsa.ExportRSAPrivateKey(), rsa.ExportRSAPublicKey(),DateTime.Now);
                    }
                    ThreadStatic<OldKey_RSA>.UpdateValue();
                }
            }

#pragma warning disable CS8618 // 在退出构造函数时，不可为 null 的字段必须包含非 null 值。请考虑添加 "required" 修饰符或声明为可为 null。
            static SafeMessageSAEA()
#pragma warning restore CS8618 // 在退出构造函数时，不可为 null 的字段必须包含非 null 值。请考虑添加 "required" 修饰符或声明为可为 null。
            {
                s_publicRaw[0] = (byte)(BitConverter.IsLittleEndian ? 0b00000001 : 0b00000000);
            }
            /// <summary>
            /// 清除旧密钥
            /// </summary>
            public static void ClearOldKey() => OldKey = null;
            public static async void Init(KeyInfo key, KeyInfo? oldKey = null)
            {
                if (s_isInit) throw new InvalidOperationException("SafeSAEA重复初始化");
                s_isInit = true;
                s_cancellationTokenSource = new();
                CurrentKey = key;

                OldKey =oldKey is null?null: Key.Create(oldKey);
  
                while (true)
                {
                    var t = s_cancellationTokenSource.Token;
                    try
                    {
                        await Task.Delay(CurrentKey.Expiration - DateTime.Now, t);
                    }
                    catch (TaskCanceledException) { }
                    catch (Exception)
                    {
                        throw;
                    }
                    if (密钥过期时发生 is not null)
                    {
                        await Task.WhenAll(密钥过期时发生.GetInvocationList().Cast<Func<Task>>().Select(x => x()));

                    }
                    if (NextKey is null)
                    {
                        OldKey = s_key;
                        ThreadStatic<OldKey_RSA>.UpdateValue();
                        s_isInit = false;
                        throw new InvalidOperationException("FTFServer密钥已过期，没有可使用的新密钥");
                    }


                    if (t.IsCancellationRequested)
                    {
                        if (s_isRetain) OldKey = s_key;
                        else OldKey = null;
                        s_cancellationTokenSource = new();
                    }
                    else OldKey = s_key;
                    CurrentKey = NextKey;
                    NextKey = null;
                    if (ThreadStatic<OldKey_RSA>.Value.rsa is not null)
                    {
                        CurrentKey.Public.AsSpan().CopyTo(s_publicRaw.AsSpan()[257..]);
                        ThreadStatic<OldKey_RSA>.Value.rsa.SignData(CurrentKey.Public.AsSpan(), s_publicRaw.AsSpan()[1..],HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
                    }
                }
            }

        }
    }
}
