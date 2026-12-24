namespace Source.Common.Engine;

public interface IOverlayMgr
{
	bool LoadOverlays();
	void UnloadOverlays();
	void CreateFragments();
	void ReSortMaterials();
	void ClearRenderLists();
	void ClearRenderLists(int sortGroup);
	void AddFragmentListToRenderList(int sortGroup, OverlayFragmentHandle_t fragment, bool disp);
	void RenderOverlays(int sortGroup);
	void SetOverlayBindProxy(int overlayId, object? bindProxy);
#if DEBUG
	void DrawDebugOverlays();
#endif
}