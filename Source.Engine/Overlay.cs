global using static Source.Engine.OverlayMgrGlobals;

using OverlayFragmentList_t = ushort;
using OverlayFragmentVector_t = System.Collections.Generic.List<Source.Engine.OverlayFragment>;

using Source.Common;
using Source.Common.Commands;
using Source.Common.Engine;
using Source.Common.MaterialSystem;
using Source.Common.Mathematics;

using System.Numerics;
using System.Runtime.CompilerServices;

namespace Source.Engine;

public static class OverlayMgrGlobals
{
	public const float OVERLAY_AVOID_FLICKER_NORMAL_OFFSET = 0.1f;
	public const int NUM_OVERLAY_TEXCOORDS = 2;

	public static ConVar r_renderoverlayfragment = new("r_renderoverlayfragment", "1");
	public static ConVar r_overlaywireframe = new("r_overlaywireframe", "0");
	public static ConVar r_overlayfadeenable = new("r_overlayfadeenable", "0");
	public static ConVar r_overlayfademin = new("r_overlayfademin", "1750.0f");
	public static ConVar r_overlayfademax = new("r_overlayfademax", "2000.0f");

	public static int g_OverlayRenderFrameID;

	public const OverlayFragmentHandle_t OVERLAY_FRAGMENT_INVALID = OverlayFragmentHandle_t.MaxValue;
	public const OverlayFragmentList_t OVERLAY_FRAGMENT_LIST_INVALID = OverlayFragmentList_t.MaxValue;

	static readonly OverlayMgr g_OverlayMgr = new();
	public static IOverlayMgr OverlayMgr() => g_OverlayMgr;
}

[InlineArray(NUM_OVERLAY_TEXCOORDS)] public struct InlineArrayNumOverlayTexCoords<T> { public T item; }

struct OverlayVert()
{
	public Vector3 Pos;
	public Vector3 Normal;
	public InlineArrayNumOverlayTexCoords<Vector2> TexCoord;
	public InlineArray2<float> LightCoord;
	public float Alpha = 1.0f;
}

class OverlayFragment
{
	public int RenderFrameID;
	public SurfaceHandle_t SurfID;
	public int Overlay;
	public OverlayFragmentHandle_t NextRender;
	public ushort MaterialSortID;
	public readonly List<OverlayVert> PrimVerts = [];
}

struct Overlay()
{
	public int Id;
	public short TexInfo;
	public short RenderOrder;
	public OverlayFragmentList_t FirstFragment;
	public readonly List<SurfaceHandle_t> Faces = [];
	public InlineArray2<float> U;
	public InlineArray2<float> V;
	public InlineArray4<Vector3> UVPoints;
	public Vector3 Origin;
	public InlineArray3<Vector3> Basis;
	public object? BindProxy;
	public float FadeDistMinSq;
	public float FadeDistMaxSq;
	public float InvFadeRangeSq;
}

class OverlayMgr : IOverlayMgr
{
	const ushort RENDER_QUEUE_INVALID = ushort.MaxValue;

	struct RenderQueueInfo
	{
		public OverlayFragmentHandle_t FirstFragment;
		public ushort NextRenderQueue;
		public ushort VertexCount;
		public ushort IndexCount;
	}

	struct RenderQueueHead
	{
		public IMaterial? Material;
		public int LightmapPage;
		public InlineArray4<RenderQueueInfo> Queue;
		public ushort RefCount;
	}

	InlineArray4<ushort> FirstRenderQueue;
	readonly PooledLinkedList<RenderQueueHead> RenderQueue = new();
	readonly List<Overlay> Overlays = [];
	readonly PooledLinkedList<OverlayFragment> Fragments = new();
	readonly PooledLinkedList<OverlayFragmentHandle_t> OverlayFragments = new();

	float FadeMin2;
	float FadeMax2;
	float FadeDelta2;

	public OverlayMgr() {
		for (int i = 0; i < (int)MatSortGroup.Max; ++i)
			FirstRenderQueue[i] = RENDER_QUEUE_INVALID;

		FadeMin2 = 0.0f;
		FadeMax2 = 0.0f;
		FadeDelta2 = 0.0f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)] ref Overlay GetOverlay(int overlay) => throw new NotImplementedException();

	[MethodImpl(MethodImplOptions.AggressiveInlining)] OverlayFragment GetOverlayFragment(OverlayFragmentHandle_t fragment) => throw new NotImplementedException();

	public void UnloadOverlays() => throw new NotImplementedException();

	ushort GetMaterialSortID(IMaterial material, int lightmapPage) => throw new NotImplementedException();

	void CleanupMaterial(ushort sortOrder) => throw new NotImplementedException();

	public void ClearRenderLists() => throw new NotImplementedException();

	bool FadeOverlayFragmentGlobal(OverlayFragment fragment) => throw new NotImplementedException();

	bool FadeOverlayFragment(ref Overlay overlay, OverlayFragment fragment) => throw new NotImplementedException();

	public void AddFragmentListToRenderList(int sortGroup, OverlayFragmentHandle_t fragment, bool bDisp) => throw new NotImplementedException();

	public void ClearRenderLists(int sortGroup) => throw new NotImplementedException();

	public void RenderOverlays(int sortGroup) => throw new NotImplementedException();

	public void SetOverlayBindProxy(int overlayID, object? bindProxy) => throw new NotImplementedException();

	bool Surf_PreClipFragment(ref Overlay overlay, OverlayFragment overlayFrag, SurfaceHandle_t surfID, OverlayFragment surfaceFrag) => throw new NotImplementedException();

	void Surf_PostClipFragment(ref Overlay overlay, OverlayFragment overlayFrag, SurfaceHandle_t surfID) => throw new NotImplementedException();

	void Surf_ClipFragment(ref Overlay overlay, OverlayFragment overlayFrag, SurfaceHandle_t surfID, OverlayFragment surfaceFrag) => throw new NotImplementedException();

	void Surf_CreateFragments(ref Overlay overlay, SurfaceHandle_t surfID) => throw new NotImplementedException();

	public void CreateFragments() => throw new NotImplementedException();

	public void ReSortMaterials() => throw new NotImplementedException();

	public bool LoadOverlays() => throw new NotImplementedException();

	void Disp_CreateFragments(ref Overlay overlay, SurfaceHandle_t surfID) => throw new NotImplementedException();

	bool Disp_PreClipFragment(ref Overlay overlay, OverlayFragmentVector_t dispFragments, SurfaceHandle_t surfID) => throw new NotImplementedException();

	void Disp_PostClipFragment(DispInfo disp, MeshReader reader, ref Overlay overlay, OverlayFragmentVector_t dispFragments, SurfaceHandle_t surfID) => throw new NotImplementedException();

	void Disp_ClipFragment(DispInfo disp, OverlayFragmentVector_t dispFragments) => throw new NotImplementedException();

	void Disp_DoClip(DispInfo disp, OverlayFragmentVector_t dispFragments, ref CollisionPlane clipPlane, float clipDistStart, int interval, int loopStart, int loopEnd, int loopInc) => throw new NotImplementedException();

	void InitTexCoords(ref Overlay overlay, OverlayFragment overlayFrag) => throw new NotImplementedException();

	void DoClipFragment(OverlayFragment fragment, ref CollisionPlane clipPlane, out OverlayFragment? front, out OverlayFragment? back) => throw new NotImplementedException();

	OverlayFragmentHandle_t AddFragmentToFragmentList(int size) => throw new NotImplementedException();

	OverlayFragmentHandle_t AddFragmentToFragmentList(OverlayFragment src) => throw new NotImplementedException();

	OverlayFragment CreateTempFragment(int size) => throw new NotImplementedException();

	OverlayFragment CopyTempFragment(OverlayFragment src) => throw new NotImplementedException();

	void DestroyTempFragment(OverlayFragment fragment) => throw new NotImplementedException();

	void BuildClipPlanes(SurfaceHandle_t surfID, OverlayFragment surfaceFrag, in Vector3 basisNormal, List<CollisionPlane> clipPlanes) => throw new NotImplementedException();

	static void Overlay_BuildBasisOrigin(ref Vector3 basisOrigin, SurfaceHandle_t surfID) => throw new NotImplementedException();

	static bool Overlay_IsBasisFlipped(ReadOnlySpan<int> flip, int axis, int component) => throw new NotImplementedException();

	static void Overlay_BuildBasis(in Vector3 basisNormal, ref Vector3 basisU, ref Vector3 basisV, bool flip) => throw new NotImplementedException();

	static void Overlay_TriTLToBR(DispInfo disp, MeshReader reader, ref Vector3 world, float u, float v, int width, in Vector3 intersectPoint) => throw new NotImplementedException();

	static void Overlay_TriBLToTR(DispInfo disp, MeshReader reader, ref Vector3 world, float u, float v, int width, in Vector3 intersectPoint) => throw new NotImplementedException();

	static void Overlay_DispUVToWorld(DispInfo disp, MeshReader reader, in Vector2 uv, ref Vector3 world, OverlayFragment surfaceFrag) => throw new NotImplementedException();

	static void Overlay_OverlayUVToOverlayPlane(in Vector3 basisOrigin, in Vector3 basisU, in Vector3 basisV, in Vector3 uvPoint, ref Vector3 planePoint) => throw new NotImplementedException();

	static void Overlay_WorldToOverlayPlane(in Vector3 basisOrigin, in Vector3 basisNormal, in Vector3 worldPoint, ref Vector3 planePoint) => throw new NotImplementedException();

	static void Overlay_OverlayPlaneToWorld(in Vector3 basisNormal, SurfaceHandle_t surfID, in Vector3 planePoint, ref Vector3 worldPoint) => throw new NotImplementedException();
}
