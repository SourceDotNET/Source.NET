namespace Source.Engine;


public static partial class CL
{
	static readonly LocalNetworkBackdoor localNetworkBackdoor = new();
	public static LocalNetworkBackdoor? LocalNetworkBackdoor;

	public static void SetupLocalNetworkBackDoor(bool useBackdoor) {
		if (useBackdoor) {
			if (LocalNetworkBackdoor == null) {
				LocalNetworkBackdoor = localNetworkBackdoor;
				LocalNetworkBackdoor.StartBackdoorMode();
			}
		}
		else {
			if (LocalNetworkBackdoor != null) {
				LocalNetworkBackdoor.StopBackdoorMode();
				LocalNetworkBackdoor = null;
				cl.ForceFullUpdate();
			}
		}
	}
}
