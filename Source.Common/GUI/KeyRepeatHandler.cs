using Source.Common.Input;

namespace Source.Common.GUI;

public enum KeyRepeatAliases
{
	Up,
	Down,
	Left,
	Right,
	Count
}

public class KeyRepeatHandler
{

	private readonly bool[,] AliasDown = new bool[MAX_JOYSTICKS, (int)KeyRepeatAliases.Count];
	private readonly double[] RepeatTimes = new double[(int)KeyRepeatAliases.Count];
	private readonly double[] NextKeyRepeat = new double[MAX_JOYSTICKS];
	private bool HaveKeyDown;

	public void KeyDown(ButtonCode code) => throw new NotImplementedException();
	public void KeyUp(ButtonCode code) => throw new NotImplementedException();
	public ButtonCode KeyRepeated() => throw new NotImplementedException();
	public void SetKeyRepeatTime(ButtonCode code, double repeat) => throw new NotImplementedException();
}
