using Microsoft.Extensions.DependencyInjection;

using Source.Common;
using Source.Common.Client;
using Source.Common.DataCache;
using Source.Common.Engine;
using Source.Common.Filesystem;
using Source.Common.MaterialSystem;
using Source.Engine.Client;

namespace Source.Engine;

/// <summary>
/// Screen library.
/// </summary>
public static class Scr
{
	public static bool Initialized;
	public static bool DisabledForLoading;
	public static bool DrawLoading;
	public static int NextDrawTick;

	public static void Init() {
		Initialized = true;
	}

	public static void BeginLoadingPlaque() {
		if (!DrawLoading) {
			EngineVGui()!.SetNotAllowedToShowGameUI(false);
			Host.AllowQueuedMaterialSystem(false);
			DrawLoading = true;

			Sound.StopAllSounds(true);
			Sound.OnLoadScreen(true);

			mdlcache.FinishPendingLoads();

			Con.ClearNotify();
			CenterStringOff();

			g_ClientDLL?.HudText(null);
			EngineVGui()!.EnabledProgressBarForNextLoad();
			EngineVGui()!.OnLevelLoadingStarted();

			clientGlobalVariables.FrameTime = 0;
			clientGlobalVariables.FrameCount = ++Host.FrameCount;
			// Ensures the screen is painted to reflect the loading state
			UpdateScreen();
			clientGlobalVariables.FrameCount = ++Host.FrameCount;
			UpdateScreen();

			clientGlobalVariables.FrameTime = cl.GetFrameTime();

			DisabledForLoading = true;
		}
	}

	public static void EndLoadingPlaque() {
		if (DrawLoading) {
			EngineVGui()?.OnLevelLoadingFinished();
			Sound.OnLoadScreen(false);
		}
		else if (Sys.ExtendedError) {
			EngineVGui()?.ShowErrorMessage();
		}

		DisabledForLoading = false;
		DrawLoading = false;
	}

	public static void UpdateScreen() {
		if (NextDrawTick != 0) {
			if (Host.TickCount < NextDrawTick)
				return;
			NextDrawTick = 0;
		}

		if (DisabledForLoading) {
			if (!Host.IsSinglePlayerGame()) {
				View.RenderGuiOnly();
			}

			return;
		}

		if (!Initialized || !Common.Initialized)
			return;

		materials.BeginFrame(Host.FrameTime);
		{
			EngineVGui()?.Simulate();
		}

		ClientDLL.FrameStageNotify(ClientFrameStage.RenderStart);
		{
			g_EngineRenderer.FrameBegin();
		}

		View.RenderView();
		CL.TakeSnapshotAndSwap();

		ClientDLL.FrameStageNotify(ClientFrameStage.RenderEnd);
		{
			g_EngineRenderer.FrameEnd();
		}

		materials.EndFrame();
	}

	public static void CenterPrint(ReadOnlySpan<char> str) { }
	public static void CenterStringOff() { }

	internal static void Shutdown() {

	}
}
