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

using static Source.Common.CollisionUtils;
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
#if DEBUG
	public static ConVar sdn_debugoverlays = new("sdn_debugoverlays", "0");
#endif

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

	[MethodImpl(MethodImplOptions.AggressiveInlining)] ref Overlay GetOverlay(int overlay) => ref Overlays.AsSpan()[overlay];

	[MethodImpl(MethodImplOptions.AggressiveInlining)] OverlayFragment GetOverlayFragment(OverlayFragmentHandle_t fragment) => Fragments[fragment];

	public void UnloadOverlays() => throw new NotImplementedException();

	ushort GetMaterialSortID(IMaterial material, int lightmapPage) {
		int i;
		for (i = RenderQueue.Head(); i != PooledLinkedList<RenderQueueHead>.INVALID_INDEX; i = RenderQueue.Next(i)) {
			if ((RenderQueue[i].Material == material) && (RenderQueue[i].LightmapPage == lightmapPage)) {
				++RenderQueue[i].RefCount;
				return (ushort)i;
			}
		}

		i = RenderQueue.AddToTail();
		ref RenderQueueHead renderQueue = ref RenderQueue[i];

		renderQueue.Material = material;
		renderQueue.LightmapPage = lightmapPage;
		renderQueue.RefCount = 1;

		for (int j = 0; j < (int)MatSortGroup.Max; ++j) {
			ref RenderQueueInfo info = ref renderQueue.Queue[j];

			info.FirstFragment = OVERLAY_FRAGMENT_INVALID;
			info.NextRenderQueue = RENDER_QUEUE_INVALID;
			info.VertexCount = 0;
			info.IndexCount = 0;
		}

		material.IncrementReferenceCount();

		return (ushort)i;
	}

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

	public void AddFragmentListToRenderList(int sortGroup, OverlayFragmentHandle_t fragment, bool disp) {
		OverlayFragmentHandle_t i;
		for (i = fragment; i != OVERLAY_FRAGMENT_INVALID; i = (OverlayFragmentHandle_t)Fragments.Next(i)) {
			OverlayFragment pFragment = GetOverlayFragment(i);

			if (!disp && pFragment.RenderFrameID == g_OverlayRenderFrameID)
				continue;

			int vertexCount = pFragment.PrimVerts.Count;
			if (vertexCount < 3)
				continue;

			Overlay overlay = Overlays[pFragment.Overlay];

			if (r_overlayfadeenable.GetBool()) {
				if (!FadeOverlayFragmentGlobal(pFragment))
					continue;
			}
			else if (overlay.FadeDistMaxSq > 0) {
				if (!FadeOverlayFragment(ref overlay, pFragment))
					continue;
			}

			pFragment.RenderFrameID = g_OverlayRenderFrameID;

			ushort materialSortID = pFragment.MaterialSortID;

			ref RenderQueueHead renderQueue = ref RenderQueue[materialSortID];
			ref RenderQueueInfo info = ref renderQueue.Queue[sortGroup];

			if (info.FirstFragment == OVERLAY_FRAGMENT_INVALID) {
				info.NextRenderQueue = FirstRenderQueue[sortGroup];
				FirstRenderQueue[sortGroup] = materialSortID;
			}

			pFragment.NextRender = info.FirstFragment;
			info.FirstFragment = i;

			Assert(info.VertexCount + vertexCount < 65535);

			info.VertexCount += (ushort)vertexCount;
			info.IndexCount += (ushort)(3 * (vertexCount - 2));
		}
	}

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

	public void RenderOverlays(int sortGroup) {
#if !SWDS
		if (r_renderoverlayfragment.GetInt() == 0) {
			ClearRenderLists(sortGroup);
			return;
		}

		using MatRenderContextPtr renderContext = new(materials);

		bool wireframeFragments = r_overlaywireframe.GetInt() != 0;
		if (wireframeFragments)
			renderContext.Bind(MatSys.MaterialWorldWireframe!);

		int currentRenderOrder = 0;
		int highestRenderOrder = 0;
		bool lightmappedMaterial = false;
		int maxIndices = renderContext.GetMaxIndicesToRender();
		while (currentRenderOrder <= highestRenderOrder) {
			ushort nextRenderQueue;
			for (ushort i = FirstRenderQueue[sortGroup]; i != RENDER_QUEUE_INVALID; i = nextRenderQueue) {
				ref RenderQueueHead renderQueueHead = ref RenderQueue[i];
				ref RenderQueueInfo renderQueue = ref renderQueueHead.Queue[sortGroup];
				nextRenderQueue = renderQueue.NextRenderQueue;

				Assert(renderQueue.VertexCount > 0);

				int maxVertices = renderContext.GetMaxVerticesToRender(!wireframeFragments ? renderQueueHead.Material : MatSys.MaterialWorldWireframe);
				if (maxVertices == 0)
					continue;

				OverlayFragmentHandle_t startFragment = renderQueue.FirstFragment;
				while (startFragment != OVERLAY_FRAGMENT_INVALID) {
					object? currentBindProxy = Overlays.AsSpan()[Fragments[startFragment].Overlay].BindProxy;

					IMesh? mesh = null;
					MeshBuilder meshBuilder = new();
					List<int> polyList = ListPool<int>.Shared.Alloc();
					int currVertexCount = 0;
					int currIndexCount = 0;
					bool boundMaterial = false;

					OverlayFragmentHandle_t fragmentHandle = startFragment;
					startFragment = OVERLAY_FRAGMENT_INVALID;

					for (; fragmentHandle != OVERLAY_FRAGMENT_INVALID; fragmentHandle = Fragments[fragmentHandle].NextRender) {
						OverlayFragment fragment = Fragments[fragmentHandle];
						ref Overlay overlay = ref Overlays.AsSpan()[fragment.Overlay];

						if (overlay.BindProxy != currentBindProxy) {
							if (startFragment == OVERLAY_FRAGMENT_INVALID)
								startFragment = fragmentHandle;
							continue;
						}

						int thisOverlayRenderOrder = overlay.RenderOrder;
						highestRenderOrder = Math.Max(thisOverlayRenderOrder, highestRenderOrder);
						if (thisOverlayRenderOrder != currentRenderOrder)
							continue;

						int vertCount = fragment.PrimVerts.Count;
						int indexCount = 3 * (vertCount - 2);

						if (mesh != null) {
							if (((currVertexCount + vertCount) > maxVertices) || ((currIndexCount + indexCount) > maxIndices)) {
								meshBuilder.FastPolygonList(0, polyList.AsSpan(), polyList.Count);
								meshBuilder.End();
								mesh.Draw();
								mesh = null;
								polyList.Clear();
								currIndexCount = currVertexCount = 0;
							}
						}

						currVertexCount += vertCount;
						currIndexCount += indexCount;

						Span<OverlayVert> verts = fragment.PrimVerts.AsSpan();

						int vertIdx;
						if (mesh == null) {
							if (!wireframeFragments && !boundMaterial) {
								renderContext.Bind(renderQueueHead.Material!, overlay.BindProxy);
								renderContext.BindLightmapPage(renderQueueHead.LightmapPage);
								lightmappedMaterial = renderQueueHead.Material!.GetPropertyFlag(MaterialPropertyTypes.NeedsLightmap) ||
									renderQueueHead.Material!.GetPropertyFlag(MaterialPropertyTypes.NeedsBumpedLightmaps);
								boundMaterial = true;
							}

							mesh = renderContext.GetDynamicMesh()!;
							meshBuilder.Begin(mesh, MaterialPrimitiveType.Triangles, Math.Min(renderQueue.VertexCount, maxVertices),
								Math.Min(renderQueue.IndexCount, maxIndices));
						}

						if (lightmappedMaterial) {
							float offset = Engine.Render.ComputeDecalLightmapOffset(fragment.SurfID);
							for (vertIdx = 0; vertIdx < vertCount; ++vertIdx) {
								ref OverlayVert vert = ref verts[vertIdx];
								byte alpha = FastFToC(vert.Alpha);
								meshBuilder.Position3fv(vert.Pos);
								meshBuilder.Normal3fv(vert.Normal);
								meshBuilder.Color4ub(255, 255, 255, alpha);
								meshBuilder.TexCoord2fv(0, vert.TexCoord[0]);
								meshBuilder.TexCoord2fv(1, vert.LightCoord);
								meshBuilder.TexCoord1f(2, offset);
								meshBuilder.AdvanceVertex();
							}
						}
						else {
							for (vertIdx = 0; vertIdx < vertCount; ++vertIdx) {
								ref OverlayVert vert = ref verts[vertIdx];
								byte alpha = FastFToC(vert.Alpha);
								meshBuilder.Position3fv(vert.Pos);
								meshBuilder.Normal3fv(vert.Normal);
								meshBuilder.Color4ub(255, 255, 255, alpha);
								meshBuilder.TexCoord2fv(0, vert.TexCoord[0]);
								meshBuilder.TexCoord2fv(1, vert.LightCoord);
								meshBuilder.TexCoord2fv(2, vert.TexCoord[1]);
								meshBuilder.AdvanceVertex();
							}
						}
						polyList.Add(vertCount);
					}

					if (mesh != null) {
						meshBuilder.FastPolygonList(0, polyList.AsSpan(), polyList.Count);
						meshBuilder.End();
						mesh.Draw();
					}

					ListPool<int>.Shared.Free(polyList);
				}
			}

			++currentRenderOrder;
		}
#endif
	}

#if DEBUG
	public void DrawDebugOverlays() {
		if (!sdn_debugoverlays.GetBool())
			return;

		Span<Vector3> corners = stackalloc Vector3[4];
		foreach (ref Overlay overlay in Overlays.AsSpan()) {
			for (int i = 0; i < 4; ++i)
				Overlay_OverlayUVToOverlayPlane(overlay.Origin, overlay.Basis[0], overlay.Basis[1], overlay.UVPoints[i], ref corners[i]);

			for (int i = 0; i < 4; ++i)
				renderUtils.RenderLine(corners[i], corners[(i + 1) % 4], new(0, 255, 0), false);

			debugoverlay.AddTextOverlay(overlay.Origin, 0, $"{overlay.Id} {host_state.WorldBrush!.TexInfo![overlay.TexInfo].Material!.GetName()} faces: {overlay.Faces.Count}");
		}
	}
#endif

	public void SetOverlayBindProxy(int overlayID, object? bindProxy) => throw new NotImplementedException();

	bool Surf_PreClipFragment(ref Overlay overlay, OverlayFragment overlayFrag, SurfaceHandle_t surfID, OverlayFragment surfaceFrag) {
		overlayFrag.PrimVerts.SetCount(4);
		Span<OverlayVert> overlayVerts = overlayFrag.PrimVerts.AsSpan();
		for (int vert = 0; vert < 4; ++vert)
			Overlay_OverlayUVToOverlayPlane(overlay.Origin, overlay.Basis[0], overlay.Basis[1], overlay.UVPoints[vert], ref overlayVerts[vert].Pos);

		InitTexCoords(ref overlay, overlayFrag);

		int vertCount = surfaceFrag.PrimVerts.Count;
		Span<OverlayVert> surfaceVerts = surfaceFrag.PrimVerts.AsSpan();
		for (int vert = 0; vert < vertCount; ++vert)
			Overlay_WorldToOverlayPlane(overlay.Origin, overlay.Basis[2], surfaceVerts[vert].Pos, ref surfaceVerts[vert].Pos);

		return true;
	}

	void Surf_PostClipFragment(ref Overlay overlay, OverlayFragment overlayFrag, SurfaceHandle_t surfID) {
#if !SWDS
		int vertCount = overlayFrag.PrimVerts.Count;

		if (vertCount == 0)
			return;

		OverlayFragmentHandle_t fragmentHandle = AddFragmentToFragmentList(vertCount);
		OverlayFragment fragment = GetOverlayFragment(fragmentHandle);

		ref BSPMSurface2 surface = ref ModelLoader.SurfaceHandleFromIndex(surfID);

		MatSysInterface.SurfaceCtx ctx = default;
		MatSys.SurfSetupSurfaceContext(ref ctx, ref surface);

		fragment.Overlay = overlay.Id;
		fragment.SurfID = surfID;

		ref readonly Vector3 normal = ref ModelLoader.MSurf_Plane(ref surface).Normal;

		OverlayFragment origOverlay = new();
		origOverlay.PrimVerts.SetCount(4);
		Span<OverlayVert> origVerts = origOverlay.PrimVerts.AsSpan();
		for (int point = 0; point < 4; ++point)
			Overlay_OverlayUVToOverlayPlane(overlay.Origin, overlay.Basis[0], overlay.Basis[1], overlay.UVPoints[point], ref origVerts[point].Pos);
		InitTexCoords(ref overlay, origOverlay);

		Span<OverlayVert> overlayVerts = overlayFrag.PrimVerts.AsSpan();
		Span<OverlayVert> fragmentVerts = fragment.PrimVerts.AsSpan();
		for (int i = 0; i < vertCount; ++i) {
			PointInQuadToBarycentric(origVerts[0].Pos, origVerts[3].Pos, origVerts[2].Pos, origVerts[1].Pos, overlayVerts[i].Pos, out Vector2 quadUV);

			ref OverlayVert vert = ref fragmentVerts[i];
			Overlay_OverlayPlaneToWorld(overlay.Basis[2], surfID, overlayVerts[i].Pos, ref vert.Pos);

			for (int texCoord = 0; texCoord < NUM_OVERLAY_TEXCOORDS; texCoord++) {
				TexCoordInQuadFromBarycentric(origVerts[0].TexCoord[texCoord], origVerts[3].TexCoord[texCoord],
					origVerts[2].TexCoord[texCoord], origVerts[1].TexCoord[texCoord], quadUV, out vert.TexCoord[texCoord]);
			}

			vert.Normal = normal;

			Vector2 uv = default;
			MatSys.SurfComputeLightmapCoordinate(ref ctx, ref surface, ref vert.Pos, ref uv);
			vert.LightCoord[0] = uv.X;
			vert.LightCoord[1] = uv.Y;

			vert.Pos += normal * OVERLAY_AVOID_FLICKER_NORMAL_OFFSET;
		}

		ref MaterialSystem_SortInfo sortInfo = ref MatSys.MaterialSortInfoArray![ModelLoader.MSurf_MaterialSortID(ref surface)];
		ref ModelTexInfo texInfo = ref host_state.WorldBrush!.TexInfo![overlay.TexInfo];
		fragment.MaterialSortID = GetMaterialSortID(texInfo.Material!, sortInfo.LightmapPageID);

		OverlayFragmentList_t frag = (OverlayFragmentList_t)OverlayFragments.Alloc();
		OverlayFragments[frag] = fragmentHandle;
		if (overlay.FirstFragment != OVERLAY_FRAGMENT_LIST_INVALID)
			OverlayFragments.LinkBefore(overlay.FirstFragment, frag);
		overlay.FirstFragment = frag;

		if (ModelLoader.MSurf_OverlayFragmentList(ref surface) != OVERLAY_FRAGMENT_INVALID)
			Fragments.LinkBefore(ModelLoader.MSurf_OverlayFragmentList(ref surface), fragmentHandle);
		ModelLoader.MSurf_OverlayFragmentList(ref surface) = fragmentHandle;
#endif
	}

	void Surf_ClipFragment(ref Overlay overlay, OverlayFragment overlayFrag, SurfaceHandle_t surfID, OverlayFragment surfaceFrag) {
		List<CollisionPlane> clipPlanes = ListPool<CollisionPlane>.Shared.Alloc();
		BuildClipPlanes(surfID, surfaceFrag, overlay.Basis[2], clipPlanes);

		OverlayFragment? clippedFrag = CopyTempFragment(overlayFrag);

		for (int plane = 0; plane < clipPlanes.Count; ++plane) {
			DoClipFragment(clippedFrag, ref clipPlanes.AsSpan()[plane], out OverlayFragment? front, out OverlayFragment? back);
			DestroyTempFragment(clippedFrag);
			clippedFrag = null;

			if (back != null)
				clippedFrag = back;

			if (front != null)
				DestroyTempFragment(front);
		}

		ListPool<CollisionPlane>.Shared.Free(clipPlanes);

		overlayFrag.PrimVerts.Clear();
		if (clippedFrag != null) {
			overlayFrag.PrimVerts.SetCount(clippedFrag.PrimVerts.Count);
			Span<OverlayVert> overlayVerts = overlayFrag.PrimVerts.AsSpan();
			Span<OverlayVert> clippedVerts = clippedFrag.PrimVerts.AsSpan();
			for (int vert = 0; vert < clippedVerts.Length; ++vert) {
				overlayVerts[vert].Pos = clippedVerts[vert].Pos;
				overlayVerts[vert].TexCoord = clippedVerts[vert].TexCoord;
			}
		}

		DestroyTempFragment(clippedFrag);
	}

	void Surf_CreateFragments(ref Overlay overlay, SurfaceHandle_t surfID) {
		OverlayFragment overlayFrag = new(), surfaceFrag = new();

		ref BSPMSurface2 surface = ref ModelLoader.SurfaceHandleFromIndex(surfID);

		int firstVert = ModelLoader.MSurf_FirstVertIndex(ref surface);
		int surfTriangleCount = ModelLoader.MSurf_VertCount(ref surface) - 2;

		for (int tri = 0; tri < surfTriangleCount; ++tri) {
			surfaceFrag.PrimVerts.SetCount(3);
			Span<OverlayVert> primVerts = surfaceFrag.PrimVerts.AsSpan();

			int vert = host_state.WorldBrush!.VertIndices![firstVert];
			ref BSPDertex pVert = ref host_state.WorldBrush!.Vertexes![vert];
			primVerts[0].Pos = pVert.Position;

			vert = host_state.WorldBrush!.VertIndices![firstVert + tri + 1];
			pVert = ref host_state.WorldBrush!.Vertexes![vert];
			primVerts[1].Pos = pVert.Position;


			vert = host_state.WorldBrush!.VertIndices![firstVert + tri + 2];
			pVert = ref host_state.WorldBrush!.Vertexes![vert];
			primVerts[2].Pos = pVert.Position;

			if (TriangleArea(surfaceFrag.PrimVerts[0].Pos, surfaceFrag.PrimVerts[1].Pos, surfaceFrag.PrimVerts[2].Pos) > 1.0f) {
				if (Surf_PreClipFragment(ref overlay, overlayFrag, surfID, surfaceFrag)) {
					Surf_ClipFragment(ref overlay, overlayFrag, surfID, surfaceFrag);
					Surf_PostClipFragment(ref overlay, overlayFrag, surfID);
				}
			}

			surfaceFrag.PrimVerts.Clear();
			overlayFrag.PrimVerts.Clear();
		}
	}

	public void CreateFragments() {
		int overlayCount = Overlays.Count;

		for (int overlay = 0; overlay < overlayCount; ++overlay) {
			ref Overlay pOverlay = ref Overlays.AsSpan()[overlay];

			int faceCount = pOverlay.Faces.Count;
			if (faceCount == 0)
				continue;

			bool flip = pOverlay.UVPoints[3].Z == 1.0f;
			pOverlay.UVPoints[3].Z = 0.0f;
			Overlay_BuildBasis(pOverlay.Basis[2], ref pOverlay.Basis[0], ref pOverlay.Basis[1], flip);

			for (int face = 0; face < faceCount; ++face) {
				SurfaceHandle_t surfID = pOverlay.Faces[face];

				if (ModelLoader.SurfaceHasDispInfo(ref ModelLoader.SurfaceHandleFromIndex(surfID)))
					Disp_CreateFragments(ref pOverlay, surfID);
				else
					Surf_CreateFragments(ref pOverlay, surfID);
			}
		}

		for (int overlay = 0; overlay < overlayCount; ++overlay) {
			ref Overlay pOverlay = ref Overlays.AsSpan()[overlay];
			OverlayFragmentList_t frag = pOverlay.FirstFragment;
			while (frag != OVERLAY_FRAGMENT_INVALID) {
				ushort iFrag = OverlayFragments[frag];
				ref OverlayFragment pFrag = ref Fragments[iFrag];
				int vertCount = pFrag.PrimVerts.Count;
				for (int iVert = 0; iVert < vertCount; ++iVert) {
					ref OverlayVert vert = ref pFrag.PrimVerts.AsSpan()[iVert];
					if (!vert.Pos.IsValid()) {
						Assert(0);
						ref ModelTexInfo texInfo = ref host_state.WorldBrush!.TexInfo![pOverlay.TexInfo];
						DevMsg(1, $"Bad overlay vert - {overlay} at ({pOverlay.Origin.X:F6}, {pOverlay.Origin.Y:F6}, {pOverlay.Origin.Z:F6}) with material '{(texInfo.Material != null ? texInfo.Material.GetName() : "")}'\n");
					}

					if (!vert.Normal.IsValid()) {
						Assert(0);
						ref ModelTexInfo texInfo = ref host_state.WorldBrush!.TexInfo![pOverlay.TexInfo];
						DevMsg(1, $"Bad overlay normal - {overlay} at ({pOverlay.Origin.X:F6}, {pOverlay.Origin.Y:F6}, {pOverlay.Origin.Z:F6}) with material '{(texInfo.Material != null ? texInfo.Material.GetName() : "")}'\n");
					}

					if (!vert.TexCoord[0].IsValid() || !vert.TexCoord[1].IsValid()) {
						Assert(0);
						ref ModelTexInfo texInfo = ref host_state.WorldBrush!.TexInfo![pOverlay.TexInfo];
						DevMsg(1, $"Bad overlay texture coords - {overlay} at ({pOverlay.Origin.X:F6}, {pOverlay.Origin.Y:F6}, {pOverlay.Origin.Z:F6}) with material '{(texInfo.Material != null ? texInfo.Material.GetName() : "")}'\n");
					}
				}
				frag = (OverlayFragmentList_t)OverlayFragments.Next(frag);
			}
		}
	}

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

	void Disp_CreateFragments(ref Overlay overlay, SurfaceHandle_t surfID) {
		OverlayFragmentVector_t dispFragments;

		throw new NotImplementedException();
	}

	bool Disp_PreClipFragment(ref Overlay overlay, OverlayFragmentVector_t dispFragments, SurfaceHandle_t surfID) => throw new NotImplementedException();

	void Disp_PostClipFragment(DispInfo disp, MeshReader reader, ref Overlay overlay, OverlayFragmentVector_t dispFragments, SurfaceHandle_t surfID) => throw new NotImplementedException();

	void Disp_ClipFragment(DispInfo disp, OverlayFragmentVector_t dispFragments) => throw new NotImplementedException();

	void Disp_DoClip(DispInfo disp, OverlayFragmentVector_t dispFragments, ref CollisionPlane clipPlane, float clipDistStart, int interval, int loopStart, int loopEnd, int loopInc) => throw new NotImplementedException();

	void InitTexCoords(ref Overlay overlay, OverlayFragment overlayFrag) {
		Span<OverlayVert> verts = overlayFrag.PrimVerts.AsSpan();

		verts[0].TexCoord[0] = new(overlay.U[0], overlay.V[0]);
		verts[1].TexCoord[0] = new(overlay.U[0], overlay.V[1]);
		verts[2].TexCoord[0] = new(overlay.U[1], overlay.V[1]);
		verts[3].TexCoord[0] = new(overlay.U[1], overlay.V[0]);

		verts[0].TexCoord[1] = new(0, 0);
		verts[1].TexCoord[1] = new(0, 1);
		verts[2].TexCoord[1] = new(1, 1);
		verts[3].TexCoord[1] = new(1, 0);
	}

	void DoClipFragment(OverlayFragment? fragment, ref CollisionPlane clipPlane, out OverlayFragment? front, out OverlayFragment? back) {
		const float OVERLAY_EPSILON = 0.0001f;

		front = null;
		back = null;

		if (fragment == null)
			return;

		Span<float> dists = stackalloc float[128];
		Span<int> sides = stackalloc int[128];
		Span<int> sideCounts = stackalloc int[3];

		sideCounts[0] = sideCounts[1] = sideCounts[2] = 0;
		Span<OverlayVert> verts = fragment.PrimVerts.AsSpan();
		int i = 0;
		for (; i < verts.Length; ++i) {
			dists[i] = Vector3.Dot(clipPlane.Normal, verts[i].Pos) - clipPlane.Dist;

			if (dists[i] > OVERLAY_EPSILON)
				sides[i] = VPlane.SIDE_FRONT;
			else if (dists[i] < -OVERLAY_EPSILON)
				sides[i] = VPlane.SIDE_BACK;
			else
				sides[i] = VPlane.SIDE_ON;

			sideCounts[sides[i]]++;
		}

		sides[i] = sides[0];
		dists[i] = dists[0];

		if (sideCounts[VPlane.SIDE_FRONT] == 0) {
			back = CopyTempFragment(fragment);
			return;
		}

		if (sideCounts[VPlane.SIDE_BACK] == 0) {
			front = CopyTempFragment(fragment);
			return;
		}

		front = CreateTempFragment(0);
		back = CreateTempFragment(0);

		int vertCount = verts.Length;
		for (i = 0; i < vertCount; ++i) {
			if (sides[i] == VPlane.SIDE_ON) {
				front.PrimVerts.Add(verts[i]);
				back.PrimVerts.Add(verts[i]);
				continue;
			}

			if (sides[i] == VPlane.SIDE_BACK)
				back.PrimVerts.Add(verts[i]);

			if (sides[i] == VPlane.SIDE_FRONT)
				front.PrimVerts.Add(verts[i]);

			if (sides[i + 1] == VPlane.SIDE_ON || sides[i + 1] == sides[i])
				continue;

			float fraction = dists[i] / (dists[i] - dists[i + 1]);

			ref OverlayVert cur = ref verts[i];
			ref OverlayVert next = ref verts[(i + 1) % vertCount];

			OverlayVert vert = new();
			vert.Pos = cur.Pos + fraction * (next.Pos - cur.Pos);
			for (int texCoord = 0; texCoord < NUM_OVERLAY_TEXCOORDS; texCoord++)
				vert.TexCoord[texCoord] = cur.TexCoord[texCoord] + fraction * (next.TexCoord[texCoord] - cur.TexCoord[texCoord]);

			front.PrimVerts.Add(vert);
			back.PrimVerts.Add(vert);
		}
	}

	OverlayFragmentHandle_t AddFragmentToFragmentList(int size) {
		OverlayFragmentHandle_t fragment = (OverlayFragmentHandle_t)Fragments.Alloc();

		OverlayFragment frag = Fragments[fragment] = new();

		frag.SurfID = Engine.Render.SURFACE_HANDLE_INVALID;
		frag.Overlay = -1;
		frag.RenderFrameID = -1;
		frag.MaterialSortID = ushort.MaxValue;
		frag.NextRender = OVERLAY_FRAGMENT_INVALID;

		if (size > 0)
			frag.PrimVerts.SetCount(size);

		return fragment;
	}

	OverlayFragmentHandle_t AddFragmentToFragmentList(OverlayFragment src) => throw new NotImplementedException();

	OverlayFragment CreateTempFragment(int size) {
		OverlayFragment dst = new();
		dst.SurfID = Engine.Render.SURFACE_HANDLE_INVALID;
		dst.Overlay = -1;
		if (size > 0)
			dst.PrimVerts.SetCount(size);

		return dst;
	}

	OverlayFragment CopyTempFragment(OverlayFragment src) {
		OverlayFragment dst = new();
		dst.SurfID = src.SurfID;
		dst.Overlay = src.Overlay;
		dst.PrimVerts.AddRange(src.PrimVerts);

		return dst;
	}

	void DestroyTempFragment(OverlayFragment? fragment) { }

	void BuildClipPlanes(SurfaceHandle_t surfID, OverlayFragment surfaceFrag, in Vector3 basisNormal, List<CollisionPlane> clipPlanes) {
		Span<OverlayVert> verts = surfaceFrag.PrimVerts.AsSpan();
		int vertCount = verts.Length;
		for (int vert = 0; vert < vertCount; ++vert) {
			Vector3 edge = verts[(vert + 1) % vertCount].Pos - verts[vert].Pos;
			VectorNormalize(ref edge);

			CollisionPlane plane = default;
			plane.Normal = basisNormal.Cross(edge);
			plane.Dist = Vector3.Dot(plane.Normal, verts[vert].Pos);
			plane.Type = (PlaneType)3;

			float distance = Vector3.Dot(plane.Normal, verts[(vert + 2) % vertCount].Pos) - plane.Dist;
			if (distance > 0.0f) {
				plane.Normal.Negate();
				plane.Dist = -plane.Dist;
			}

			clipPlanes.Add(plane);
		}
	}

	static float TriangleArea(in Vector3 v0, in Vector3 v1, in Vector3 v2) {
		VectorSubtract(v1, v0, out Vector3 edge0);
		VectorSubtract(v2, v0, out Vector3 edge1);
		CrossProduct(edge0, edge1, out Vector3 cross);
		return VectorLength(cross) * 0.5f;
	}

	static void Overlay_BuildBasisOrigin(ref Vector3 basisOrigin, SurfaceHandle_t surfID) => throw new NotImplementedException();

	static bool Overlay_IsBasisFlipped(ReadOnlySpan<int> flip, int axis, int component) => throw new NotImplementedException();

	static void Overlay_BuildBasis(in Vector3 basisNormal, ref Vector3 basisU, ref Vector3 basisV, bool flip) {
		Assert(basisNormal.IsValid());

		if (!basisNormal.IsValid())
			return;

		basisV = basisNormal.Cross(basisU);

		if (flip)
			basisV.Negate();
	}

	static void Overlay_TriTLToBR(DispInfo disp, MeshReader reader, ref Vector3 world, float u, float v, int width, in Vector3 intersectPoint) => throw new NotImplementedException();

	static void Overlay_TriBLToTR(DispInfo disp, MeshReader reader, ref Vector3 world, float u, float v, int width, in Vector3 intersectPoint) => throw new NotImplementedException();

	static void Overlay_DispUVToWorld(DispInfo disp, MeshReader reader, in Vector2 uv, ref Vector3 world, OverlayFragment surfaceFrag) => throw new NotImplementedException();

	static void Overlay_OverlayUVToOverlayPlane(in Vector3 basisOrigin, in Vector3 basisU, in Vector3 basisV, in Vector3 uvPoint, ref Vector3 planePoint) {
		planePoint = (uvPoint.X * basisU) + (uvPoint.Y * basisV);
		planePoint += basisOrigin;
	}

	static void Overlay_WorldToOverlayPlane(in Vector3 basisOrigin, in Vector3 basisNormal, in Vector3 worldPoint, ref Vector3 planePoint) {
		Vector3 delta = worldPoint - basisOrigin;
		float distance = Vector3.Dot(basisNormal, delta);
		planePoint = worldPoint - (distance * basisNormal);
	}

	static void Overlay_OverlayPlaneToWorld(in Vector3 basisNormal, SurfaceHandle_t surfID, in Vector3 planePoint, ref Vector3 worldPoint) {
		CollisionPlane surfacePlane = ModelLoader.MSurf_Plane(ref ModelLoader.SurfaceHandleFromIndex(surfID));
		VectorNormalize(ref surfacePlane.Normal);
		float distanceToSurface = Vector3.Dot(surfacePlane.Normal, planePoint) - surfacePlane.Dist;

		float denom = Vector3.Dot(surfacePlane.Normal, basisNormal);
		float distance;
		if (denom != 0.0f)
			distance = (1.0f / denom) * distanceToSurface;
		else
			distance = distanceToSurface;

		worldPoint = planePoint - (basisNormal * distance);
	}
}
