using Source.Common.Formats.Keyvalues;
using Source.Common.GarrysMod.Lua;
using Source.Common.GUI;
using Source.Common.Input;

namespace Source.GUI.Controls;

public class URLLabel : Label
{
	string? URL;
	bool Underline;

	public URLLabel(Panel? parent, ReadOnlySpan<char> panelName, ReadOnlySpan<char> text, ReadOnlySpan<char> url) : base(parent, panelName, text) {
		URL = null;
		Underline = false;

		if (!url.IsEmpty && strlen(url) > 0)
			SetURL(url);
	}

	public void SetURL(ReadOnlySpan<char> url) => URL = url.ToString();

#if GMOD_DLL
	internal static void RequestOpenURL(ReadOnlySpan<char> url) {
		if (url.Length > 2048 || url.Contains('\n') || url.Contains('\r'))
			return;

		if (!url.StartsWith("http://") && !url.StartsWith("https://"))
			return;

		ILuaInterface? menu = get?.LuaShared()?.GetLuaInterface((byte)State.Menu);
		if (menu == null)
			return;

		menu.PushSpecial(Special.Glob);
		menu.GetField(-1, "RequestOpenURL");
		menu.PushString(url);
		menu.CallFunctionProtected(1, 0, true);
		menu.Pop(1);
	}
#endif

	public override void OnMousePressed(ButtonCode code) {
		if (code == ButtonCode.MouseLeft && URL != null)
#if GMOD_DLL
			RequestOpenURL(URL);
#else
			system.ShellExecute("open", URL);
#endif
	}

	public override void ApplySettings(KeyValues resourceData) {
		base.ApplySettings(resourceData);

		ReadOnlySpan<char> url = resourceData.GetString("URLText", null);
		if (!url.IsEmpty && strlen(url) > 0) {
			if (url[0] == '#') {
				ReadOnlySpan<char> localized = Localize.Find(url);
				if (!localized.IsEmpty)
					SetURL(localized);
			}
			else
				SetURL(url);
		}
	}

	public override void GetSettings(KeyValues outResourceData) {
		base.GetSettings(outResourceData);
		if (URL != null)
			outResourceData.SetString("URLText", URL);
	}

	// ReadOnlySpan<char> GetDescription() { }

	public override void ApplySchemeSettings(IScheme scheme) {
		SetFont(scheme.GetFont("DefaultUnderline", IsProportional()));
		base.ApplySchemeSettings(scheme);
		SetCursor(CursorCode.Hand);
	}
}