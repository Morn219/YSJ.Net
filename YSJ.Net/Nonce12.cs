 using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace YSJ.Net
{
    /// <summary>
    /// 线程不安全，One和Two代表通信的两端，双端共用一个AesGcm
    /// </summary>
    struct Nonce12_One
    {
        ulong _l;
        int _h;
        public  void Increment(Span<byte> buffer)
        {
            try
            {
                _l=checked(_l+1);
            }
            catch (OverflowException)
            {
                _h = checked(_h + 1);
                _l = 0;
            }
            Unsafe.WriteUnaligned(ref buffer[0],_l);
            Unsafe.WriteUnaligned(ref buffer[8], _h);
        }
        public void Reset()
        {
            _l = 0;
            _h = 0;
        }
    }

    struct Nonce12_Two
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
                _h = checked(_h -1);
                _l = 0;
            }
            Unsafe.WriteUnaligned(ref buffer[0], _l);
            Unsafe.WriteUnaligned(ref buffer[8], _h);
        }
        public void Reset()
        {
            _l = 0;
            _h = -1;
        }
    }

    struct ReverseNonce12_One
    {
        ulong _l;
        int _h;

        public void Increment(Span<byte>buffer)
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
            Unsafe.WriteUnaligned(ref buffer[0], BinaryPrimitives.ReverseEndianness(_l));
            Unsafe.WriteUnaligned(ref buffer[8], BinaryPrimitives.ReverseEndianness(_h));
        }
        public void Reset()
        {
            _l = 0;
            _h = 0;
        }
    }

    struct ReverseNonce12_Two
    {
        ulong _l;
        int _h;
        public ReverseNonce12_Two()
        {
            _h = -1;
        }
        public void Increment(Span<byte>buffer)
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
            Unsafe.WriteUnaligned(ref buffer[0], BinaryPrimitives.ReverseEndianness(_l));
            Unsafe.WriteUnaligned(ref buffer[8], BinaryPrimitives.ReverseEndianness(_h));
        }
        public void Reset()
        {
            _l = 0;
            _h = -1;
        }
    }
}
