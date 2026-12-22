
using Source.Common.Formats.Keyvalues;
using Source.Common.GUI;

namespace Source.GUI.Controls;

public enum ProgressDir
{
	East,
	West,
	North,
	South
}

public class ProgressBar : Panel
{
	public static Panel Create_ProgressBar() => new ProgressBar(null, null);

	protected ProgressDir ProgressDirection;
	protected double Progress;
	int SegmentGap;
	int SegmentWide;
	int BarInset;
	int BarMargin;
	string? DialogVar;

	public ProgressBar(Panel? parent, ReadOnlySpan<char> name) : base(parent, name) {
		Progress = 0;
		DialogVar = null;
		SetSegmentInfo(4, 8);
		SetBarInset(4);
		SetMargin(0);
		ProgressDirection = ProgressDir.East;
	}

	public void SetSegmentInfo(int gap, int width) {
		SegmentGap = gap;
		SegmentWide = width;
	}
	public int GetDrawnSegmentCount() {
		GetSize(out int wide, out _);
		int segmentTotal = wide / (SegmentGap + SegmentWide);
		return (int)(segmentTotal * Progress);
	}

	public override void PaintBackground() {
		GetSize(out int wide, out int tall);
		Surface.DrawSetColor(GetBgColor());
		Surface.DrawFilledRect(0, 0, wide, tall);
	}

	public override void OnDialogVariablesChanged(KeyValues variables) {
		if (DialogVar != null) {
			int val = variables.GetInt(DialogVar, -1);
			if (val >= 0)
				SetProgress(val / 100.0f);
		}
	}

	public double GetProgress() => Progress;

	public void SetProgress(double progress) {
		if (progress != Progress) {
			Progress = Math.Clamp(progress, 0, 1);
			Repaint();
		}
	}

	public override void ApplySchemeSettings(IScheme scheme) {
		base.ApplySchemeSettings(scheme);

		SetFgColor(GetSchemeColor("ProgressBar.FgColor", scheme));
		SetBgColor(GetSchemeColor("ProgressBar.BgColor", scheme));
		SetBorder(scheme.GetBorder("ButtonDepressedBorder"));
	}

	public static bool ConstructTimeRemainingString(Span<char> output, TimeUnit_t startTime, TimeUnit_t currentTime, float currentProgress, float lastProgressUpdateTime, bool addRemainingSuffix) {
		Assert(lastProgressUpdateTime <= currentTime);

		output[0] = '\0';

		TimeUnit_t timeElapsed = lastProgressUpdateTime - startTime;
		TimeUnit_t totalTime = timeElapsed / currentProgress;

		int secondsRemaining = (int)(totalTime - timeElapsed);
		if (lastProgressUpdateTime < currentTime) {
			float progressRate = (float)(currentProgress / timeElapsed);
			float extrapolatedProgress = (float)(progressRate * (currentTime - startTime));
			float extrapolatedTotalTime = (float)((currentTime - startTime) / extrapolatedProgress);
			secondsRemaining = (int)(extrapolatedTotalTime - timeElapsed);
		}

		if (secondsRemaining == 0 && (totalTime - timeElapsed) > 0)
			secondsRemaining = 1;

		int minutesRemaining = secondsRemaining / 60;
		secondsRemaining %= 60;

		Span<char> secondsBuf = stackalloc char[16];
		secondsRemaining.TryFormat(secondsBuf, out int secondsLen);

		if (minutesRemaining > 0) {
			Span<char> minutesBuf = stackalloc char[16];
			minutesRemaining.TryFormat(minutesBuf, out int minutesLen);

			ReadOnlySpan<char> unlocalizedString = "#vgui_TimeLeftMinutesSeconds";
			if (minutesRemaining == 1 && secondsRemaining == 1)
				unlocalizedString = "#vgui_TimeLeftMinuteSecond";
			else if (minutesRemaining == 1)
				unlocalizedString = "#vgui_TimeLeftMinuteSeconds";
			else if (secondsRemaining == 1)
				unlocalizedString = "#vgui_TimeLeftMinutesSecond";

			Span<char> unlocString = stackalloc char[64];
			strcpy(unlocString, unlocalizedString);
			if (addRemainingSuffix)
				strcat(unlocString, "Remaining");

			Localize.ConstructString(output, Localize.Find(unlocString), minutesBuf[..minutesLen], secondsBuf[..secondsLen]);
		}
		else if (secondsRemaining > 0) {
			ReadOnlySpan<char> unlocalizedString = "#vgui_TimeLeftSeconds";
			if (secondsRemaining == 1)
				unlocalizedString = "#vgui_TimeLeftSecond";

			Span<char> unlocString = stackalloc char[64];
			strcpy(unlocString, unlocalizedString);
			if (addRemainingSuffix)
				strcat(unlocString, "Remaining");

			Localize.ConstructString(output, Localize.Find(unlocString), secondsBuf[..secondsLen]);
		}
		else
			return false;

		return true;
	}

	public int GetBarInset() => BarInset;
	public void SetBarInset(int pixels) => BarInset = pixels;
	public int GetMargin() => BarMargin;
	public void SetMargin(int pixels) => BarMargin = pixels;

	public override void ApplySettings(KeyValues resourceData) {
		Progress = resourceData.GetFloat("progress", 0.0f);

		ReadOnlySpan<char> dialogVar = resourceData.GetString("variable", "");
		if (!dialogVar.IsEmpty && dialogVar.Length > 0) {
			DialogVar = new(dialogVar);
		}

		base.ApplySettings(resourceData);
	}

	public override void Paint() {
		GetSize(out int wide, out int tall);

		int segmentTotal = 0, segmentsDrawn = 0;
		int x = 0, y = 0;

		switch (ProgressDirection) {
			case ProgressDir.West:
				wide -= 2 * BarMargin;
				x = wide - BarMargin;
				y = BarInset;
				segmentTotal = wide / (SegmentGap + SegmentWide);
				segmentsDrawn = (int)(segmentTotal * Progress);
				break;

			case ProgressDir.East:
				wide -= 2 * BarMargin;
				x = BarMargin;
				y = BarInset;
				segmentTotal = wide / (SegmentGap + SegmentWide);
				segmentsDrawn = (int)(segmentTotal * Progress);
				break;

			case ProgressDir.North:
				tall -= 2 * BarMargin;
				x = BarInset;
				y = tall - BarMargin;
				segmentTotal = tall / (SegmentGap + SegmentWide);
				segmentsDrawn = (int)(segmentTotal * Progress);
				break;

			case ProgressDir.South:
				tall -= 2 * BarMargin;
				x = BarInset;
				y = BarMargin;
				segmentTotal = tall / (SegmentGap + SegmentWide);
				segmentsDrawn = (int)(segmentTotal * Progress);
				break;
		}

		Surface.DrawSetColor(GetFgColor());
		for (int i = 0; i < segmentsDrawn; i++) {
			PaintSegment(ref x, ref y, tall, wide);
		}
	}

	private void PaintSegment(ref int x, ref int y, int tall, int wide) {
		switch (ProgressDirection) {
			case ProgressDir.East:
				x += SegmentGap;
				Surface.DrawFilledRect(x, y, x + SegmentWide, y + tall - (y * 2));
				x += SegmentWide;
				break;

			case ProgressDir.West:
				x -= SegmentGap + SegmentWide;
				Surface.DrawFilledRect(x, y, x + SegmentWide, y + tall - (y * 2));
				break;

			case ProgressDir.North:
				y -= SegmentGap + SegmentWide;
				Surface.DrawFilledRect(x, y, x + wide - (x * 2), y + SegmentWide);
				break;

			case ProgressDir.South:
				y += SegmentGap;
				Surface.DrawFilledRect(x, y, x + wide - (x * 2), y + SegmentWide);
				y += SegmentWide;
				break;
		}
	}
}


public class ContinuousProgressBar : ProgressBar
{
	protected double PreviousProgress;
	protected Color ColorGain;
	protected Color ColorLoss;

	public ContinuousProgressBar(Panel? parent, string name) : base(parent, name) {

	}
}

