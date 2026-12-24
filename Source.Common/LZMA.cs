using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Source.Common;

public static class LZMA
{
	public const int LZMA_ID = ('A' << 24) | ('M' << 16) | ('Z' << 8) | 'L';

	[StructLayout(LayoutKind.Sequential, Pack = 1)]
	public struct Header
	{
		public uint ID;
		public uint ActualSize;
		public uint LZMASize;
		public InlineArray5<byte> Properties;
	}

	public static bool IsCompressed(ReadOnlySpan<byte> input) {
		if (input.Length < Unsafe.SizeOf<Header>())
			return false;

		return MemoryMarshal.Read<Header>(input).ID == LZMA_ID;
	}

	public static uint GetActualSize(ReadOnlySpan<byte> input) {
		if (!IsCompressed(input))
			return 0;

		return MemoryMarshal.Read<Header>(input).ActualSize;
	}

	public static unsafe uint Uncompress(ReadOnlySpan<byte> input, Span<byte> output) {
		uint actualSize = GetActualSize(input);
		if (actualSize == 0)
			return 0;

		Header header = MemoryMarshal.Read<Header>(input);
		int headerSize = Unsafe.SizeOf<Header>();
		if (header.LZMASize > (uint)(input.Length - headerSize) || actualSize > (uint)output.Length) {
			Assert(false);
			return 0;
		}

		byte[] properties = ((ReadOnlySpan<byte>)header.Properties).ToArray();
		uint dictionarySize = BinaryPrimitives.ReadUInt32LittleEndian(properties.AsSpan(1));
		BinaryPrimitives.WriteUInt32LittleEndian(properties.AsSpan(1), Math.Min(dictionarySize, actualSize));

		SevenZip.Compression.LZMA.Decoder decoder = new();
		decoder.SetDecoderProperties(properties);

		fixed (byte* inputPtr = input)
		fixed (byte* outputPtr = output) {
			using UnmanagedMemoryStream inStream = new(inputPtr + headerSize, header.LZMASize);
			using UnmanagedMemoryStream outStream = new(outputPtr, 0, actualSize, FileAccess.Write);
			decoder.Code(inStream, outStream, header.LZMASize, actualSize, null);

			if (outStream.Position != actualSize) {
				Assert(false);
				return 0;
			}
		}

		return actualSize;
	}
}
