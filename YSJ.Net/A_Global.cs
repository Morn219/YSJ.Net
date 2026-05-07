using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics.Arm;
using System.Security.Cryptography;
using System.Text;

[module: SkipLocalsInit]
namespace YSJ.Net
{
    public static class GlobalExtension
    {
        public static readonly ECCurve s_curve = ECCurve.NamedCurves.nistP256;
        [ThreadStatic]
        static ECDiffieHellman? ts_ECDiffieHellman;
        extension(ECDiffieHellmanPublicKey publicKey)
        {
            public void ToByteSpan_256( Span<byte> buffer)
            {
                var q = publicKey.ExportParameters().Q;
                q.X.AsSpan().CopyTo(buffer);
                q.Y.AsSpan().CopyTo(buffer[32..]);
            }
        }
        extension(ECDiffieHellman)
        {
            public static (byte[] key, byte[] SelfPublicKey) DeriveKeyFromSHA256(Span<byte> remotePublicKey)
            {
     
                var para = new ECParameters() { Q = { X = remotePublicKey[..32].ToArray(), Y = remotePublicKey[32..].ToArray() }, Curve = s_curve };

                if (ts_ECDiffieHellman is null) ts_ECDiffieHellman = ECDiffieHellman.Create(para);
                else ts_ECDiffieHellman.ImportParameters(para);

                var r = ts_ECDiffieHellman.PublicKey;
                ts_ECDiffieHellman.GenerateKey(s_curve);
                var s = ts_ECDiffieHellman.PublicKey.ExportParameters().Q;

#pragma warning disable CS8602 // 解引用可能出现空引用。
                return (ts_ECDiffieHellman.DeriveKeyFromHash(r, HashAlgorithmName.SHA256), [.. s.X, .. s.Y]);
#pragma warning restore CS8602 // 解引用可能出现空引用。
            }
            /// <summary>
            /// 
            /// </summary>
            /// <param name="remotePublicKey">x(32)+y(32)</param>
            /// <returns></returns>
            public static ECDiffieHellmanPublicKey ToPublicKey256(Span<byte> remotePublicKey)
            {
                var para = new ECParameters() { Q = { X = remotePublicKey[..32].ToArray(), Y = remotePublicKey[32..].ToArray() }, Curve = s_curve };
                if (ts_ECDiffieHellman is null) ts_ECDiffieHellman = ECDiffieHellman.Create(para);
                else ts_ECDiffieHellman.ImportParameters(para);
                return ts_ECDiffieHellman.PublicKey;
            }

        }



    }

    /// <summary>
    /// 支持创建随时更新的threadstatic变量
    /// </summary>
    /// <typeparam name="T">请在构造函数中实现更新逻辑</typeparam>
    static class ThreadStatic<T> where T :  new()
    {
        class Wrapper
        {
            public T Value;
            readonly WeakReference<Wrapper> weakReference;
            public Wrapper()
            {
                weakReference = new(this);
                keyValues.TryAdd(weakReference, null);
                Value = new();
            }
            ~Wrapper()
            {
                keyValues.Remove(weakReference, out _);
            }

        }
        static readonly ConcurrentDictionary<WeakReference<Wrapper>, object?> keyValues = [];

        [ThreadStatic]
        static Wrapper? wrapper;
        /// <summary>
        /// 获取线程本地变量
        /// </summary>
        public static T Value
        {
            get
            {
                wrapper ??= new();
                return wrapper.Value;
            }
        }
        /// <summary>
        /// 更新所有线程上的值（所有线程上会重新构造新的类）
        /// </summary>
        public static void UpdateValue()
        {
            foreach (var i in keyValues.Keys)
            {
                if (i.TryGetTarget(out Wrapper? target))
                {
                    target.Value = new();
                }
            }
        }

    }

    static class Conditional
    {
        static readonly ConcurrentDictionary<object, DateTime> resources = [];
        [Conditional("DEBUG")]
        public static void PrintDebug(string content)
        {
            Console.WriteLine(content);
        }
        [Conditional("WARNING")]
        public static void PrintWarning(string content)
        {
            Console.WriteLine($"\x1b[31m{content}\x1b[0m");
        }
        [Conditional("RESOURCE")]
        public static void PrintResource(string content)
        {
            Console.WriteLine($"\x1b[32m{content}\x1b[0m");
        }
        [Conditional("RESOURCE")]
        public static void AddResource(object resource)
        {
            if (!resources.TryAdd(resource, DateTime.Now)) throw new ArgumentException($"Type:{resource.GetType().FullName}，ToString:{resource}\t资源重复", nameof(resource));
        }
        [Conditional("RESOURCE")]
        public static void DeleteResource(object resource)
        {
            if (!resources.TryRemove(resource, out _)) throw new ArgumentException($"Type:{resource.GetType().FullName}，ToString:{resource}\t资源不存在", nameof(resource));
        }
        [Conditional("RESOURCE")]
        public static void PrinbAllResources()
        {
            StringBuilder sb = new();
            sb.Append($"\x1b[32m所有正在驻留的资源如下：\x1b[0m\n");
            foreach (var i in resources) sb.Append($"类型：{i.Key.GetType().FullName}，哈希值：{i.Key.GetHashCode()}，起始时间：\x1b[32m{i.Value}\x1b[0m\n");
            Console.Write(sb);
        }
        [Conditional("RESOURCE")]
        public static void PrinbResourcesThanTime(TimeSpan span)
        {
            StringBuilder sb = new();
   
            sb.Append($"\x1b[32m已驻留时间超过 {span} 的资源如下：\x1b[0m\n");
            foreach (var i in resources)
            {
                TimeSpan span_r;
                if ((span_r = DateTime.Now - i.Value) > span)
                {
                    sb.Append($"类型：{i.Key.GetType().FullName}，哈希值：{i.Key.GetHashCode()}，起始时间：{i.Value}，驻留时间：\x1b[31m{span_r}\x1b[0m\n");
                }
            }
            Console.Write(sb);
        }
    }
}
