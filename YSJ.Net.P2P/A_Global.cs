using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace YSJ.Net.P2P
{
    public static class A_Global
    {
        extension(IPEndPoint endPoint)
        {

            public  int ToBytes(Span<byte> destination)
            {
                if (!endPoint.Address.TryWriteBytes(destination[1..], out var count)) throw new ArgumentOutOfRangeException(nameof(destination));
                destination[0] = (byte)count;
                BinaryPrimitives.WriteInt32LittleEndian(destination[(1 + count)..], endPoint.Port);
                return 1 + count + 4;
            }
            public static IPEndPoint FromBytes(ReadOnlySpan<byte> source)
            {
                int count = source[0];
                IPAddress address = new(source.Slice(1, count));
                return new(address, BinaryPrimitives.ReadInt32LittleEndian(source[(1 + count)..]));
            }

        }
    }
}
