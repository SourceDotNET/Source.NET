
using Source.Common;
using Source.Common.Client;
using Source.Common.Engine;
using Source.Common.MaterialSystem;
using Source.Common.Mathematics;
using Source.Engine.Client;

using System.Numerics;
using System.Runtime.InteropServices;

namespace Source.Engine;

public static class View
{
	public static void RenderGuiOnly() {
		materials.BeginFrame(Host.FrameTime);
		EngineVGui().Simulate();
		g_EngineRenderer.FrameBegin();
		RenderGuiOnly_NoSwap();
		g_EngineRenderer.FrameEnd();
		materials.EndFrame();
		Shader.SwapBuffers();
	}

	private static void RenderGuiOnly_NoSwap() {
		using MatRenderContextPtr renderContext = new(materials);
		renderContext.ClearBuffers(true, true);

		EngineVGui().Paint(PaintMode.UIPanels | PaintMode.Cursor);
	}

	internal static void RenderView() {
		bool canRenderWorld = cl.IsActive();
		if (!canRenderWorld) {
			RenderGuiOnly_NoSwap();
		}
		else {
			Render.CheckForLightingConfigChanges();
#if !SWDS
			ViewRects screenrect = videoMode.GetClientViewRect();
			g_ClientDLL!.View_Render(screenrect);
#endif
		}
	}


	public static void SetMainView(in Vector3 origin, in QAngle angles) {
		g_EngineRenderer.SetMainView(in origin, in angles);
	}

	internal static void Shutdown() {

	}
}

#if !SWDS
public class RenderView(EngineVGui EngineVGui) : IRenderView
{
	public void TouchLight(DLight light) {
		int i = Array.IndexOf(CL.DLights, light);
		if (i >= 0 && i < Constants.MAX_DLIGHTS)
			Render.DLightChanged |= 1 << i;
	}

	public virtual void Push2DView(ViewSetup view, ClearFlags flags, ITexture? renderTarget, Frustum frustumPlanes) {
		g_EngineRenderer.Push2DView(in view, flags, renderTarget, ref frustumPlanes);
	}

	public virtual void PopView(Frustum frustumPlanes) {
		g_EngineRenderer.PopView(ref frustumPlanes);
	}


	public virtual void VGui_Paint(PaintMode mode) {
		EngineVGui.Paint(mode);
	}

	public virtual void SetMainView(in Vector3 origin, in QAngle angles) {
		g_EngineRenderer.SetMainView(in origin, in angles);
	}

	public void DrawBrushModel(IClientEntity baseentity, Model model, in Vector3 origin, in QAngle angles) {
		R_DrawBrushModel(baseentity, model, origin, angles, RenderDepthMode.Normal, true, true);
	}

	public void DrawBrushModelEx(IClientEntity baseentity, Model model, in Vector3 origin, in QAngle angles, DrawBrushModelMode mode) {
		bool drawOpaque = mode != DrawBrushModelMode.DrawTranslucentOnly;
		bool drawTranslucent = mode != DrawBrushModelMode.DrawOpaqueOnly;
		R_DrawBrushModel(baseentity, model, origin, angles, RenderDepthMode.Normal, drawOpaque, drawTranslucent);
	}

	public void DrawBrushModelShadow(IClientRenderable renderable) => R_DrawBrushModelShadow(renderable);

	public void DrawIdentityBrushModel(IWorldRenderList list, Model model) {
		throw new NotImplementedException();
	}

	public void SceneBegin() => g_EngineRenderer.DrawSceneBegin();
	public void SceneEnd() => g_EngineRenderer.DrawSceneEnd();
	public void ViewDrawFade(Span<byte> color, IMaterial? fadeMaterial) => g_EngineRenderer.ViewDrawFade(color, fadeMaterial);

	public void ViewSetupVisEx(bool novis, ReadOnlySpan<Vector3> origins, out uint returnFlags) => g_EngineRenderer.ViewSetupVisEx(novis, origins, out returnFlags);

	public Span<byte> GetAreaBits() => cl.AreaBits;

	public void SetAreaState(ReadOnlySpan<byte> areaBits, ReadOnlySpan<byte> areaPortalBits) {
		areaBits[..Constants.MAX_AREA_STATE_BYTES].CopyTo(cl.AreaBits);
		areaPortalBits[..Constants.MAX_AREA_PORTAL_STATE_BYTES].CopyTo(cl.AreaPortalBits);
		cl.AreaBitsValid = true;
	}

	public IWorldRenderList? CreateWorldList() => g_EngineRenderer.CreateWorldList();
	public void BuildWorldLists(IWorldRenderList? list, ref WorldListInfo info, int forceViewLeaf, ReadOnlySpan<VisOverrideData> visData, bool shadowDepth, Span<float> reflectionWaterHeight) => g_EngineRenderer.BuildWorldLists(list, ref info, forceViewLeaf, visData, shadowDepth, reflectionWaterHeight);
	public void DrawWorldLists(IWorldRenderList? list, uint flags, float waterZAdjust) => g_EngineRenderer.DrawWorldLists(list, flags, waterZAdjust);
	public void DrawTranslucentSurfaces(IWorldRenderList? list, int sortIndex, uint flags, bool shadowDepth) => GLRSurf.Shader_DrawTranslucentSurfaces(list!, sortIndex, flags, shadowDepth);
	public bool LeafContainsTranslucentSurfaces(IWorldRenderList? list, int sortIndex, uint flags) => GLRSurf.Shader_LeafContainsTranslucentSurfaces(list!, sortIndex, flags);
	public void GetVisibleFogVolume(in Vector3 eyePoint, ref VisibleFogVolumeInfo info) => R_GetVisibleFogVolume(in eyePoint, ref info);
	public void SetFogVolumeState(int fogVolume, bool useHeightFog) => R_SetFogVolumeState(fogVolume, useHeightFog);

	struct BoxIntersectWaterContext : ISpatialLeafEnumerator
	{
		public bool FoundWaterLeaf;
		public int LeafWaterDataID;

		public bool EnumerateLeaf(int leaf, nint context) {
			if (host_state.WorldBrush!.Leafs![leaf].LeafWaterDataID == LeafWaterDataID) {
				FoundWaterLeaf = true;
				return false;
			}
			return true;
		}
	}

	public bool DoesBoxIntersectWaterVolume(in Vector3 mins, in Vector3 maxs, int leafWaterDataID) {
		BoxIntersectWaterContext context = default;
		context.FoundWaterLeaf = false;
		context.LeafWaterDataID = leafWaterDataID;
		g_ToolBSPTree.EnumerateLeavesInBox(in mins, in maxs, ref context, 0);
		return context.FoundWaterLeaf;
	}
	public void BeginUpdateLightmaps() => g_EngineRenderer.BeginUpdateLightmaps();
	public void EndUpdateLightmaps() => g_EngineRenderer.EndUpdateLightmaps();

	public void Push3DView(in ViewSetup viewRender, ClearFlags clearFlags, ITexture? rtColor, Frustum frustum, ITexture? rtDepth) => g_EngineRenderer.Push3DView(in viewRender, clearFlags, rtColor, ref frustum, rtDepth);

	public int GetViewEntity() => cl.ViewEntity;

	public float r_blend = 1;
	public Vector3 r_colormod = new(1, 1, 1);
	public bool IsBlendingOrModulating { get; private set; }
	public void CheckBlend() {
		IsBlendingOrModulating = r_blend != 1.0f || r_colormod[0] != 1.0f || r_colormod[1] != 1.0f || r_colormod[2] != 1.0f;
	}
	public void SetBlend(float blend) {
		r_blend = blend;
		CheckBlend();
	}
	public float GetBlend() => r_blend;
	public void SetColorModulation(Vector3 mod) {
		r_colormod = mod;
		CheckBlend();
	}
	public void SetColorModulation(ReadOnlySpan<float> mod) {
		r_colormod = MemoryMarshal.Cast<float, Vector3>(mod)[0];
		CheckBlend();
	}
	public Vector3 GetColorModulation() => r_colormod;


	public void Draw3DDebugOverlays() {
		DebugOverlay.DrawAllOverlays();
	}
}
#endif
