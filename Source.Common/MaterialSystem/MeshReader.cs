using System.Numerics;
using System.Runtime.InteropServices;

namespace Source.Common.MaterialSystem;

public struct MeshReaderDesc
{
	public ReadOnlyMemory<byte> Vertices;
	public ReadOnlyMemory<ushort> Indices;
	public int VertexSize;
	public int PositionOffset;
	public int NormalOffset;
	public int TangentSOffset;
	public int TangentTOffset;
	public InlineArray8<int> TexCoordOffset;
}

public class BaseMeshReader
{
	protected MeshDesc Desc;
	protected MeshReaderDesc ReaderDesc;
	protected IMesh? Mesh;
	protected int MaxVertices = -1;
	protected int MaxIndices = -1;

	public void BeginRead(IMesh mesh, int firstVertex = 0, int numVertices = 0, int firstIndex = 0, int numIndices = 0) {
		if (numVertices < 0)
			numVertices = mesh.VertexCount();
		if (numIndices < 0)
			numIndices = mesh.IndexCount();

		Mesh = mesh;
		MaxVertices = numVertices;
		MaxIndices = numIndices;
		mesh.ModifyBegin(firstVertex, numVertices, firstIndex, numIndices, ref Desc);
	}

	public void EndRead() {
		Assert(Mesh != null);
		Mesh.ModifyEnd(ref Desc);
		Mesh = null;
	}

	public void BeginRead_Direct(in MeshReaderDesc desc, int numVertices, int numIndices) {
		ReaderDesc = desc;

		MaxVertices = numVertices;
		MaxIndices = numIndices;
	}

	public void Reset() {

	}
}

public class MeshReader : BaseMeshReader
{
	public int NumIndices() => MaxIndices;
	public ushort Index(int index) {
		Assert((index >= 0) && (index < MaxIndices));
		return ReaderDesc.Indices.Span[index];
	}
	public ref readonly Vector3 Position(int vertex) {
		Assert(vertex >= 0 && vertex < MaxVertices);
		return ref MemoryMarshal.AsRef<Vector3>(ReaderDesc.Vertices.Span[(vertex * ReaderDesc.VertexSize + ReaderDesc.PositionOffset)..]);
	}
	public uint Color(int vertex) {
		throw new NotImplementedException();
	}
	public ReadOnlySpan<float> TexCoord(int vertex, int stage) {
		throw new NotImplementedException();
	}
	public void TexCoord2F(int vertex, int stage, out float s, out float t) {
		ref readonly Vector2 texCoord = ref TexCoord2F(vertex, stage);
		s = texCoord.X;
		t = texCoord.Y;
	}
	public ref readonly Vector2 TexCoord2F(int vertex, int stage) {
		Assert(vertex >= 0 && vertex < MaxVertices);
		return ref MemoryMarshal.AsRef<Vector2>(ReaderDesc.Vertices.Span[(vertex * ReaderDesc.VertexSize + ReaderDesc.TexCoordOffset[stage])..]);
	}
	public int NumBoneWeights(){
		throw new NotImplementedException();
	}
	public float Wrinkle(int vertex){
		throw new NotImplementedException();
	}
	public ref readonly Vector3 Normal(int vertex){
		Assert(vertex >= 0 && vertex < MaxVertices);
		return ref MemoryMarshal.AsRef<Vector3>(ReaderDesc.Vertices.Span[(vertex * ReaderDesc.VertexSize + ReaderDesc.NormalOffset)..]);
	}
	public void Normal(int vertex, out Vector3 normal) => normal = Normal(vertex);
	public float BoneWeight(int vertex){
		throw new NotImplementedException();
	}
}
