global using static Source.Engine.OverlayMgrGlobals;

using OverlayFragmentList_t = ushort;
using OverlayFragmentVector_t = System.Collections.Generic.List<Source.Engine.OverlayFragment>;

using CommunityToolkit.HighPerformance;

using Source.Common;
using Source.Common.Commands;
using Source.Common.Engine;
using Source.Common.Formats.BSP;
using Source.Common.MaterialSystem;
using Source.Common.Mathematics;

using System.Numerics;
using System.Runtime.CompilerServices;

using static Source.Common.Mathematics.MathLib;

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

	public void ClearRenderLists() {
		for (int i = 0; i < (int)MatSortGroup.Max; ++i)
			ClearRenderLists(i);

		if (r_overlayfadeenable.GetBool()) {
			float fadeMin = r_overlayfademin.GetFloat();
			float fadeMax = r_overlayfademax.GetFloat();
			FadeMin2 = fadeMin * fadeMin;
			FadeMax2 = fadeMax * fadeMax;
			FadeDelta2 = 1.0f / (FadeMax2 - FadeMin2);
		}
	}

	bool FadeOverlayFragmentGlobal(OverlayFragment fragment) => throw new NotImplementedException();

	bool FadeOverlayFragment(ref Overlay overlay, OverlayFragment fragment) => throw new NotImplementedException();

	public void AddFragmentListToRenderList(int sortGroup, OverlayFragmentHandle_t fragment, bool bDisp) => throw new NotImplementedException();

	public void ClearRenderLists(int sortGroup) {
		g_OverlayRenderFrameID++;
		ushort nextRenderQueue;

		for (int i = FirstRenderQueue[sortGroup]; i != RENDER_QUEUE_INVALID; i = nextRenderQueue) {
			ref RenderQueueInfo renderQueue = ref RenderQueue[i].Queue[sortGroup];
			nextRenderQueue = renderQueue.NextRenderQueue;

			renderQueue.VertexCount = 0;
			renderQueue.IndexCount = 0;
			renderQueue.FirstFragment = OVERLAY_FRAGMENT_INVALID;
			renderQueue.NextRenderQueue = RENDER_QUEUE_INVALID;
		}

		FirstRenderQueue[sortGroup] = RENDER_QUEUE_INVALID;
	}

	public void RenderOverlays(int sortGroup) => throw new NotImplementedException();

	public void SetOverlayBindProxy(int overlayID, object? bindProxy) => throw new NotImplementedException();

	bool Surf_PreClipFragment(ref Overlay overlay, OverlayFragment overlayFrag, SurfaceHandle_t surfID, OverlayFragment surfaceFrag) => throw new NotImplementedException();

	void Surf_PostClipFragment(ref Overlay overlay, OverlayFragment overlayFrag, SurfaceHandle_t surfID) => throw new NotImplementedException();

	void Surf_ClipFragment(ref Overlay overlay, OverlayFragment overlayFrag, SurfaceHandle_t surfID, OverlayFragment surfaceFrag) => throw new NotImplementedException();

	void Surf_CreateFragments(ref Overlay overlay, SurfaceHandle_t surfID) => throw new NotImplementedException();

	public void CreateFragments() => throw new NotImplementedException();

	public void ReSortMaterials() => throw new NotImplementedException();

	public bool LoadOverlays() {
		MapLoadHelper lh = new(LumpIndex.Overlays);
		MapLoadHelper lh2 = new(LumpIndex.WaterOverlays);
		MapLoadHelper lhOverlayFades = new(LumpIndex.OverlayFades);

		if ((lh.LumpSize % Unsafe.SizeOf<BSPOverlay>()) != 0)
			return false;
		BSPOverlay[] overlaysIn = lh.LoadLumpData<BSPOverlay>();

		if ((lh2.LumpSize % Unsafe.SizeOf<BSPWaterOverlay>()) != 0)
			return false;
		BSPWaterOverlay[] waterOverlaysIn = lh2.LoadLumpData<BSPWaterOverlay>();

		if ((lhOverlayFades.LumpSize % Unsafe.SizeOf<BSPOverlayFade>()) != 0)
			return false;
		BSPOverlayFade[] overlayFadesIn = lhOverlayFades.LoadLumpData<BSPOverlayFade>();

		int overlayCount = lh.LumpSize / Unsafe.SizeOf<BSPOverlay>();
		int waterOverlayCount = lh2.LumpSize / Unsafe.SizeOf<BSPWaterOverlay>();
		int overlayFadeCount = lhOverlayFades.LumpSize / Unsafe.SizeOf<BSPOverlayFade>();

#if DEBUG
		Warning($"loading overlays countt: {overlayCount}, water: {waterOverlayCount}, fade: {overlayFadeCount}\n");
#endif

		Overlays.SetCount(overlayCount + waterOverlayCount);

		for (int overlay = 0; overlay < overlayCount; ++overlay) {
			ref BSPOverlay overlayIn = ref overlaysIn[overlay];
			ref Overlay overlayOut = ref Overlays.AsSpan()[overlay];

			overlayOut.Id = overlay;
			overlayOut.TexInfo = overlayIn.TexInfo;
			if (overlayOut.TexInfo < 0 || overlayOut.TexInfo >= lh.GetMap().NumTexInfo)
				Error($"COverlayMgr::LoadOverlays: overlay {overlay} has invalid texinfo {overlayOut.TexInfo} ({lh.GetMap().NumTexInfo} texinfos).");

			overlayOut.RenderOrder = (short)overlayIn.GetRenderOrder();
			if (overlayOut.RenderOrder >= (short)BSPFileCommon.OVERLAY_NUM_RENDER_ORDERS)
				Error($"COverlayMgr::LoadOverlays: invalid render order ({overlayOut.RenderOrder}) for an overlay.");

			overlayOut.U[0] = overlayIn.U[0];
			overlayOut.U[1] = overlayIn.U[1];
			overlayOut.V[0] = overlayIn.V[0];
			overlayOut.V[1] = overlayIn.V[1];

			if (overlay < overlayFadeCount) {
				ref BSPOverlayFade overlayFadeIn = ref overlayFadesIn[overlay];
				overlayOut.FadeDistMinSq = overlayFadeIn.FadeDistMinSq;
				overlayOut.FadeDistMaxSq = overlayFadeIn.FadeDistMaxSq;

				float fadeRangeSq = overlayFadeIn.FadeDistMaxSq - overlayFadeIn.FadeDistMinSq;
				overlayOut.InvFadeRangeSq = fadeRangeSq > 0.0f ? 1.0f / fadeRangeSq : 1.0f;
			}
			else {
				overlayOut.FadeDistMinSq = -1.0f;
				overlayOut.FadeDistMaxSq = 0;
				overlayOut.InvFadeRangeSq = 1.0f;
			}

			VectorCopy(overlayIn.Origin, out overlayOut.Origin);

			VectorCopy(overlayIn.UVPoints[0], out overlayOut.UVPoints[0]);
			VectorCopy(overlayIn.UVPoints[1], out overlayOut.UVPoints[1]);
			VectorCopy(overlayIn.UVPoints[2], out overlayOut.UVPoints[2]);
			VectorCopy(overlayIn.UVPoints[3], out overlayOut.UVPoints[3]);

			VectorCopy(overlayIn.BasisNormal, out overlayOut.Basis[2]);

			overlayOut.Basis[0].X = overlayOut.UVPoints[0].Z;
			overlayOut.Basis[0].Y = overlayOut.UVPoints[1].Z;
			overlayOut.Basis[0].Z = overlayOut.UVPoints[2].Z;

			if (overlayOut.Basis[0].X == 0.0f && overlayOut.Basis[0].Y == 0.0f && overlayOut.Basis[0].Z == 0.0f)
				Warning($"Bad overlay basis at ({overlayOut.Origin.X:F6} {overlayOut.Origin.Y:F6} {overlayOut.Origin.Z:F6})!\n");

			CrossProduct(overlayOut.Basis[2], overlayOut.Basis[0], out overlayOut.Basis[1]);
			VectorNormalize(ref overlayOut.Basis[1]);

			overlayOut.UVPoints[0].Z = 0.0f;
			overlayOut.UVPoints[1].Z = 0.0f;
			overlayOut.UVPoints[2].Z = 0.0f;

			if (overlayIn.GetFaceCount() > BSPFileCommon.OVERLAY_BSP_FACE_COUNT)
				Error($"COverlayMgr::LoadOverlays: overlay {overlay} has {overlayIn.GetFaceCount()} faces, max is {BSPFileCommon.OVERLAY_BSP_FACE_COUNT}.");

			overlayOut.Faces.SetCount(overlayIn.GetFaceCount());
			for (int face = 0; face < overlayIn.GetFaceCount(); ++face) {
				if (overlayIn.Faces[face] < 0 || overlayIn.Faces[face] >= lh.GetMap().NumSurfaces)
					Error($"COverlayMgr::LoadOverlays: overlay {overlay} face {face} refers to surface {overlayIn.Faces[face]} ({lh.GetMap().NumSurfaces} surfaces).");

				overlayOut.Faces[face] = overlayIn.Faces[face];
			}

			overlayOut.FirstFragment = OVERLAY_FRAGMENT_LIST_INVALID;
			overlayOut.BindProxy = null;
		}

		for (int waterOverlay = 0; waterOverlay < waterOverlayCount; ++waterOverlay) {
			ref BSPWaterOverlay waterOverlayIn = ref waterOverlaysIn[waterOverlay];
			ref Overlay overlayOut = ref Overlays.AsSpan()[overlayCount + waterOverlay];

			overlayOut.Id = overlayCount + waterOverlay;
			overlayOut.TexInfo = waterOverlayIn.TexInfo;
			if (overlayOut.TexInfo < 0 || overlayOut.TexInfo >= lh2.GetMap().NumTexInfo)
				Error($"COverlayMgr::LoadOverlays: water overlay {waterOverlay} has invalid texinfo {overlayOut.TexInfo} ({lh2.GetMap().NumTexInfo} texinfos).");

			overlayOut.RenderOrder = (short)waterOverlayIn.GetRenderOrder();
			if (overlayOut.RenderOrder >= (short)BSPFileCommon.OVERLAY_NUM_RENDER_ORDERS)
				Error($"COverlayMgr::LoadOverlays: invalid render order ({overlayOut.RenderOrder}) for an overlay.");

			overlayOut.U[0] = waterOverlayIn.U[0];
			overlayOut.U[1] = waterOverlayIn.U[1];
			overlayOut.V[0] = waterOverlayIn.V[0];
			overlayOut.V[1] = waterOverlayIn.V[1];

			VectorCopy(waterOverlayIn.Origin, out overlayOut.Origin);

			VectorCopy(waterOverlayIn.UVPoints[0], out overlayOut.UVPoints[0]);
			VectorCopy(waterOverlayIn.UVPoints[1], out overlayOut.UVPoints[1]);
			VectorCopy(waterOverlayIn.UVPoints[2], out overlayOut.UVPoints[2]);
			VectorCopy(waterOverlayIn.UVPoints[3], out overlayOut.UVPoints[3]);

			VectorCopy(waterOverlayIn.BasisNormal, out overlayOut.Basis[2]);

			overlayOut.Basis[0].X = overlayOut.UVPoints[0].Z;
			overlayOut.Basis[0].Y = overlayOut.UVPoints[1].Z;
			overlayOut.Basis[0].Z = overlayOut.UVPoints[2].Z;

			if (overlayOut.Basis[0].X == 0.0f && overlayOut.Basis[0].Y == 0.0f && overlayOut.Basis[0].Z == 0.0f)
				Warning($"Bad overlay basis at ({overlayOut.Origin.X:F6} {overlayOut.Origin.Y:F6} {overlayOut.Origin.Z:F6})!\n");

			CrossProduct(overlayOut.Basis[2], overlayOut.Basis[0], out overlayOut.Basis[1]);
			VectorNormalize(ref overlayOut.Basis[1]);

			overlayOut.UVPoints[0].Z = 0.0f;
			overlayOut.UVPoints[1].Z = 0.0f;
			overlayOut.UVPoints[2].Z = 0.0f;

			if (waterOverlayIn.GetFaceCount() > BSPFileCommon.WATEROVERLAY_BSP_FACE_COUNT)
				Error($"COverlayMgr::LoadOverlays: water overlay {waterOverlay} has {waterOverlayIn.GetFaceCount()} faces, max is {BSPFileCommon.WATEROVERLAY_BSP_FACE_COUNT}.");

			overlayOut.Faces.SetCount(waterOverlayIn.GetFaceCount());
			for (int face = 0; face < waterOverlayIn.GetFaceCount(); ++face) {
				if (waterOverlayIn.Faces[face] < 0 || waterOverlayIn.Faces[face] >= lh2.GetMap().NumSurfaces)
					Error($"COverlayMgr::LoadOverlays: water overlay {waterOverlay} face {face} refers to surface {waterOverlayIn.Faces[face]} ({lh2.GetMap().NumSurfaces} surfaces).");

				overlayOut.Faces[face] = waterOverlayIn.Faces[face];
			}

			overlayOut.FirstFragment = OVERLAY_FRAGMENT_LIST_INVALID;
			overlayOut.BindProxy = null;
		}

		return true;
	}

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
