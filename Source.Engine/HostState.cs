namespace Source.Engine;

using Source.Common;
using Source.Common.DataCache;
using Source.Common.Engine;
using Source.Common.Mathematics;

using System.Numerics;

using static Source.Dbg;
public enum HostStates
{
	NewGame,
	LoadGame,
	ChangeLevelSP,
	ChangeLevelMP,
	Run,
	GameShutdown,
	Shutdown,
	Restart
}
public class HostState : IHostState
{
	private IMDLCache? _mdlCache; private IMDLCache mdlCache => _mdlCache ??= Singleton<IMDLCache>();
	private ServerGlobalVariables? _serverGlobalVariables; private ServerGlobalVariables serverGlobalVariables => _serverGlobalVariables ??= Singleton<ServerGlobalVariables>();

	public HostStates CurrentState;
	public HostStates NextState;
	public Vector3 Location;
	public QAngle Angles;
	public InlineArray128<char> LevelName;
	public InlineArray128<char> LandmarkName;
	public InlineArray128<char> SaveName;
	public double ShortFrameTime;
	public bool ActiveGame;
	public bool RememberingLocation;
	public bool BackgroundLevel;
	public bool WaitingForConnection;

	IEngine eng = null!;

	public HostState() {
		((IHostState)this).Init();
	}

	void IHostState.Init() {
		eng = Host.Engine;
		SetState(HostStates.Run, true);
		CurrentState = HostStates.Run;
		NextState = HostStates.Run;
		ActiveGame = false;
		LevelName[0] = '\0';
		SaveName[0] = '\0';
		LandmarkName[0] = '\0';
		RememberingLocation = false;
		BackgroundLevel = false;
		Location = new();
		Angles = new();
		WaitingForConnection = false;
		ShortFrameTime = 1.0;
	}

	void IHostState.Frame(double time) {
		while (true) {
			HostStates oldState = CurrentState;
			try {
				switch (CurrentState) {
					case HostStates.NewGame:
						mdlCache.BeginMapLoad();
						State_NewGame();
						break;
					case HostStates.LoadGame:
						mdlCache.BeginMapLoad();
						State_LoadGame();
						break;
					case HostStates.ChangeLevelMP:
						mdlCache.BeginMapLoad();
						ShortFrameTime = 0.5;
						State_ChangeLevelMP();
						break;
					case HostStates.ChangeLevelSP:
						mdlCache.BeginMapLoad();
						ShortFrameTime = 1.5;
						State_ChangeLevelSP();
						break;
					case HostStates.Run:
						State_Run(time);
						break;
					case HostStates.GameShutdown:
						State_GameShutdown();
						break;
					case HostStates.Shutdown:
						State_Shutdown();
						break;
					case HostStates.Restart:
						// mdl cache...
						State_Restart();
						break;
				}
			}
			catch (HostErrorException) {
				break; // exit loop after unwind
			}

			if (oldState == HostStates.Run) break;
			if (oldState == HostStates.Shutdown || oldState == HostStates.Restart) break;
		}
	}

	void IHostState.RunGameInit() {
		Assert(!ActiveGame);
		SV.ServerGameDLL?.GameInit();
		ActiveGame = true;
		serverGlobalVariables.MapLoadFailed = false;
	}

	void IHostState.NewGame(ReadOnlySpan<char> mapName, bool rememberLocation, bool background) {
		strcpy(LevelName, mapName);
		LandmarkName[0] = '\0';
		WaitingForConnection = true;
		BackgroundLevel = background;
		//if (rememberLocation) 
		//RememberLocation();

		SetNextState(HostStates.NewGame);
	}

	void IHostState.LoadGame(ReadOnlySpan<char> mapName, bool rememberLocation) {
		throw new NotImplementedException();
	}

	void IHostState.ChangeLevelSP(ReadOnlySpan<char> newLevel, ReadOnlySpan<char> landmarkName) {
		strcpy(LevelName, newLevel);
		strcpy(LandmarkName, landmarkName);
		SetNextState(HostStates.ChangeLevelSP);
	}

	void IHostState.ChangeLevelMP(ReadOnlySpan<char> newLevel, ReadOnlySpan<char> landmarkName) {
		// Steam3Server().NotifyOfLevelChange();
		strcpy(LevelName, newLevel);
		strcpy(LandmarkName, landmarkName);
		SetNextState(HostStates.ChangeLevelMP);
	}

	void IHostState.GameShutdown() {
		if (CurrentState != HostStates.Shutdown && CurrentState != HostStates.Restart && CurrentState != HostStates.GameShutdown)
			SetNextState(HostStates.GameShutdown);
	}

	void IHostState.Shutdown() => SetNextState(HostStates.Shutdown);

	void IHostState.Restart() => SetNextState(HostStates.Restart);

	bool IHostState.IsShuttingDown() => CurrentState == HostStates.Shutdown || CurrentState == HostStates.Restart || CurrentState == HostStates.GameShutdown;

	void IHostState.OnClientConnected() {

	}

	void IHostState.OnClientDisconnected() {

	}

	void IHostState.SetSpawnPoint(in Vector3 position, in QAngle angle) {
		Angles = angle;
		Location = position;
		RememberingLocation = true;
	}

	public void SetState(HostStates newState, bool clearNext) {
		CurrentState = newState;
		if (clearNext)
			NextState = newState;
	}

	public void SetNextState(HostStates nextState) {
		Assert(CurrentState == HostStates.Run);
		NextState = nextState;
	}

	// The State_ functions execute that states code right away. The external API queues the state changes to happen during
	// the state machines processing loop.

	protected void State_NewGame() {
		if (Host.ValidGame()) {
			if (SV.ServerGameClients == null)
				SV.InitGameDLL();

			if (SV.ServerGameClients == null) {
				Warning("Can't start game, no valid server.dll loaded\n");
			}
			else {
				if (Host.NewGame(((ReadOnlySpan<char>)LevelName).SliceNullTerminatedString(), false, BackgroundLevel)) {
					// succesfully started the new game
					SetState(HostStates.Run, true);
					return;
				}
			}
		}

#if !SWDS
		Scr.EndLoadingPlaque();
#endif
		// new game failed
		Msg("NewGame failed!\n");
		GameShutdown();
		SetState(HostStates.Run, true);
	}
	protected void State_LoadGame() {

	}
	protected void State_ChangeLevelMP() {
		if (Host.ValidGame()) {
			// Steam3Server().NotifyOfLevelChange();

#if !SWDS
			// start progress bar immediately for multiplayer level transitions
			EngineVGui().EnabledProgressBarForNextLoad();
#endif
			if (Host.Changelevel(false, LevelName, LandmarkName)) {
				SetState(HostStates.Run, true);
				return;
			}
		}

		// fail
		ConMsg("Unable to change level!\n");
		SetState(HostStates.Run, true);

		IGameEvent? ev = g_GameEventManager.CreateEvent("server_changelevel_failed");
		if (ev != null) {
			ev.SetString("levelname", LevelName);
			g_GameEventManager.FireEvent(ev);
		}
	}
	protected void State_ChangeLevelSP() {

	}

	// TODO: IsClientActive, IsClientConnected?

	static bool firstRunFrame = true;
	protected void State_Run(double frameTime) {
		Host.RunFrame(frameTime);

		switch (NextState) {
			case HostStates.Run: break;
			case HostStates.LoadGame:
			case HostStates.NewGame:
#if !SWDS
				Scr.BeginLoadingPlaque();
#endif
				goto case HostStates.GameShutdown;

			case HostStates.Shutdown:
			case HostStates.Restart:
			case HostStates.GameShutdown:
				SetState(HostStates.GameShutdown, false);
				break;

			case HostStates.ChangeLevelMP:
			case HostStates.ChangeLevelSP:
				SetState(NextState, true);
				break;

			default: SetState(HostStates.Run, true); break;
		}
	}
	protected void State_GameShutdown() {
		if (Host.serverDLL != null) {
			// Steam3Server().NotifyOfLevelChange();
			serverPluginHandler.LevelShutdown();
#if !SWDS

#endif
		}

		GameShutdown();
		Host.ShutdownServer();
		switch (NextState) {
			case HostStates.LoadGame:
			case HostStates.NewGame:
			case HostStates.Shutdown:
			case HostStates.Restart:
				SetState(NextState, true);
				break;
			default:
				SetState(HostStates.Run, true);
				break;
		}
	}

	private void GameShutdown() {
		if (ActiveGame) {
			Host.serverDLL?.GameShutdown();
			ActiveGame = false;
		}
	}

	protected void State_Shutdown() {
		eng.SetNextState(IEngine.State.Close);
	}
	protected void State_Restart() {
		State_Shutdown();
		eng.SetQuitting(IEngine.Quit.Restart);
	}
}
