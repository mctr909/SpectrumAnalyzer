using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SignalProcess;
using static SignalProcess.BaseSpectrum;
using static SpectrumAnalyzerNet.Forms.Settings;

namespace SpectrumAnalyzerNet;

public class Drawer : IDisposable {
	private const int LabelWidth = 48;
	private const int KeyboardHeight = 20;
	private const float LimitMinAmp = 1e-6f;
	private static readonly Font FONT = new("Consolas", 11f);
	private static readonly RectangleF LevelGaugeOffset = new(-2f, -9f, LabelWidth, 0f);

	#region 色設定定数
	private const int HueMax = 1279;
	private static readonly uint[] HueLUT = new uint[HueMax + 1];
	private static readonly Pen POctBorder = new(Color.FromArgb(95, 95, 71), 1.0f);
	private static readonly Pen PKeyBorder = new(Color.FromArgb(63, 63, 63), 1.0f);
	private static readonly Pen PWhiteKey = new(Color.FromArgb(31, 31, 31), 1.0f);
	private static readonly Pen PBlackKey = new(Color.FromArgb(0, 0, 0), 1.0f);
	private static readonly Pen PLevelMajor = new(Color.FromArgb(81, 81, 0), 1.0f);
	private static readonly Pen PLevelMinor = new(Color.FromArgb(47, 47, 47), 1.0f);
	private static readonly Pen PFreqMajor = new(Color.FromArgb(91, 91, 91), 1.0f);
	private static readonly Pen PFreqMinor = new(Color.FromArgb(91, 91, 91), 1.0f)
	{
		DashStyle = DashStyle.Custom,
		DashPattern = [1, 3]
	};
	private static readonly Pen PCurve = new(Color.FromArgb(0, 241, 0), 1.0f);
	private static readonly Pen PThreshold = new(Color.FromArgb(255, 0, 0), 1.0f);
	private static readonly Pen PPeak = new(Color.FromArgb(0, 207, 207), 1.0f);
	private static readonly Brush BSurface = new Pen(Color.FromArgb(81, 167, 255, 167)).Brush;
	private static readonly Brush BAutogain = new Pen(Color.FromArgb(111, 0, 255, 255)).Brush;
	private static readonly Brush BMax = new Pen(Color.FromArgb(111, 255, 255, 255)).Brush;
	#endregion

	#region 変数
	private int KeyboardBottom;
	private int GraphWidth;
	private int GraphHeight;
	private float GraphLeft;
	private float Max;
	private float SmoothedMax;
	//
	private Bitmap ChartF = new(1, 1, PixelFormat.Format32bppArgb);
	private Bitmap ChartB = new(1, 1, PixelFormat.Format32bppArgb);
	private Bitmap ScrollF = new(1, 1, PixelFormat.Format32bppArgb);
	private Bitmap ScrollB = new(1, 1, PixelFormat.Format32bppArgb);
	private Graphics GChartF;
	private Graphics GChartB;
	private Graphics GScrollF;
	private Graphics GScrollB;
	//
	private uint[]? HueMap;
	//
	private readonly float[] Data = new float[BankCount * 3 + 3];
	private readonly PointF[] GpPoints = new PointF[BankCount + 2];
	private readonly GraphicsPath Gp = new();
	#endregion

	static Drawer() {
		for (int v = 0; v <= HueMax; v++) {
			int r, g, b, a;
			a = (int)(v * 0.25);
			if (a > 255) {
				a = 255;
			}
			switch (v / 256) {
			case 0:
				r = 0;
				g = 0;
				b = 255;
				break;
			case 1:
				r = 0;
				g = v - 256;
				b = 255;
				break;
			case 2:
				r = 0;
				g = 255;
				b = 255 - (v - 512);
				break;
			case 3:
				r = v - 768;
				g = 255;
				b = 0;
				break;
			case 4:
				r = 255;
				g = 255 - (v - 1024);
				b = 0;
				break;
			default:
				r = 255;
				g = 0;
				b = 0;
				break;
			}
			var hue = (uint)a;
			hue <<= 8;
			hue |= (uint)r;
			hue <<= 8;
			hue |= (uint)g;
			hue <<= 8;
			hue |= (uint)b;
			HueLUT[v] = hue;
		}
	}

	public Drawer() {
		GChartF = Graphics.FromImage(ChartF);
		GChartB = Graphics.FromImage(ChartB);
		GScrollF = Graphics.FromImage(ScrollF);
		GScrollB = Graphics.FromImage(ScrollB);
		var dbMin = GetdB(LimitMinAmp);
		for (int i = 0; i<Data.Length; i++) {
			Data[i] = dbMin;
		}
	}

	public void Dispose() {
		GChartF.Dispose();
		GChartB.Dispose();
		GScrollF.Dispose();
		GScrollB.Dispose();
		ChartF.Dispose();
		ChartB.Dispose();
		ScrollF.Dispose();
		ScrollB.Dispose();
	}

	public void Update(BaseSpectrum spectrum) {
		Max = spectrum.Max;
		SmoothedMax = spectrum.SmoothedMax;
		float gain;
		if (EnableNormalize) {
			gain = 1.0f / Max;
		} else if (EnableAutoGain) {
			gain = 1.0f / SmoothedMax;
		} else {
			gain = MathF.Pow(10, -DisplayMaxDb / 20.0f);
		}
		var src = spectrum.DisplayData;
		for (int i = 0; i < Data.Length; i++) {
			Data[i] = GetdB(gain * src[i]);
		}
	}

	public void Resize(int width, int chartHeight, int scrollHeight) {
		Dispose();
		//
		ChartF = new Bitmap(width, chartHeight, PixelFormat.Format32bppArgb);
		ChartB = new Bitmap(width, chartHeight, PixelFormat.Format32bppArgb);
		ScrollF = new Bitmap(width, scrollHeight, PixelFormat.Format32bppArgb);
		ScrollB = new Bitmap(width, scrollHeight, PixelFormat.Format32bppArgb);
		GChartF = Graphics.FromImage(ChartF);
		GChartB = Graphics.FromImage(ChartB);
		GScrollF = Graphics.FromImage(ScrollF);
		GScrollB = Graphics.FromImage(ScrollB);
		GChartF.SmoothingMode = SmoothingMode.None;
		GChartB.SmoothingMode = SmoothingMode.None;
		GScrollF.SmoothingMode = SmoothingMode.None;
		GScrollB.SmoothingMode = SmoothingMode.None;
		//
		GraphHeight = chartHeight - KeyboardHeight;
		KeyboardBottom = GraphHeight + KeyboardHeight - 1;
		GraphWidth = width - LabelWidth;
		GraphLeft = LabelWidth - (float)GraphWidth / BankCount + 1;
		HueMap = new uint[scrollHeight * (width + (4 - width) % 4)];
		//
		DrawBackground();
	}

	public void Flush(PictureBox chart, PictureBox scroll) {
		chart.BackgroundImage = ChartB;
		chart.Image = ChartF;
		scroll.BackgroundImage = ScrollB;
		scroll.Image = ScrollF;
	}

	public void Draw() {
		GChartF.Clear(Color.Transparent);
		GScrollF.Clear(Color.Transparent);
		if (EnableAutoGain) {
			DrawGain(SmoothedMax, BAutogain);
		}
		if (EnableNormalize) {
			DrawGain(Max, BMax);
		}
		if (DisplayPeak) {
			DrawPeak(PeakIndex, PPeak);
		}
		if (DisplayCurve) {
			DrawCurve(CurveIndex, PCurve);
		} else {
			DrawSurface(CurveIndex, BSurface);
		}
		if (DisplayThreshold) {
			DrawCurve(ThresholdIndex, PThreshold);
		}
		if (DisplayPeak) {
			ScrollHue(PeakIndex);
		} else {
			ScrollHue(CurveIndex);
		}
	}

	public void DrawBackground() {
		GChartB.Clear(Color.Black);
		GScrollB.Clear(Color.Black);
		if (DisplayFreq) {
			DrawLevelGauge();
			DrawFreqGauge();
		} else {
			DrawPianoRoll(HALFTONE_COUNT);
			DrawLevelGauge();
		}
		GChartB.DrawLine(POctBorder, LabelWidth, 0, LabelWidth, ChartF.Height);
		GChartB.DrawLine(POctBorder, LabelWidth, GraphHeight, ChartF.Width, GraphHeight);
		GChartB.DrawLine(POctBorder, LabelWidth, KeyboardBottom, ChartF.Width, KeyboardBottom);
	}

	private void DrawGain(float linear, Brush color) {
		var db = GetdB(linear);
		var norm = Math.Clamp(db / DisplayRangeDb, 0, 1);
		var py = norm * GraphHeight;
		var barHeight = GraphHeight - py;
		GChartF.FillRectangle(color, 0, py, LabelWidth, barHeight);
	}

	private void DrawPeak(int startIndex, Pen color) {
		var dx = (float)GraphWidth / BankCount;
		for (int ix = 0; ix < BankCount; ix++) {
			var val = Data[startIndex + ix];
			if (val > DisplayRangeDb) {
				var px = GraphLeft + ix * dx;
				var py = DbToY(val);
				GChartF.DrawLine(color, px, GraphHeight, px, py);
			}
		}
	}

	private void DrawCurve(int startIndex, Pen color) {
		Gp.Reset();
		var x0 = (float)LabelWidth;
		var y0 = DbToY(Data[startIndex]);
		var dx = (float)BankCount / GraphWidth;
		for (int x = 0; x < GraphWidth; x++) {
			var ixD = x * dx;
			var ixI = (int)ixD;
			var a2b = ixD - ixI;
			var i = startIndex + ixI;
			var val = Data[i] * (1.0f - a2b) + Data[i+1] * a2b;
			var x1 = Math.Max(GraphLeft + x, LabelWidth);
			var y1 = DbToY(val);
			Gp.AddLine(x0, y0, x1, y1);
			x0 = x1;
			y0 = y1;
		}
		GChartF.DrawPath(color, Gp);
	}

	private void DrawSurface(int startIndex, Brush color) {
		var dx = (float)GraphWidth / BankCount;
		for (int ix = 0; ix < BankCount; ix++) {
			GpPoints[ix].X = GraphLeft + ix * dx;
			GpPoints[ix].Y = DbToY(Data[startIndex + ix]);
		}
		GpPoints[BankCount].X = GraphLeft + GraphWidth;
		GpPoints[BankCount].Y = GraphHeight;
		GpPoints[BankCount + 1].X = GraphLeft;
		GpPoints[BankCount + 1].Y = GraphHeight;
		Gp.Reset();
		Gp.AddLines(GpPoints);
		GChartF.FillPath(color, Gp);
	}

	private void ScrollHue(int startIndex) {
	}

	private void DrawLevelGauge() {
		var dbMax = EnableAutoGain || EnableNormalize ? 0 : DisplayMaxDb;
		var dbMin = dbMax + DisplayRangeDb;
		var dbRange = dbMax - dbMin;
		if (GraphHeight >= dbRange * 4) {
			draw(6, 1);
		} else if(GraphHeight >= dbRange * 2) {
			draw(6, 2);
		} else if (GraphHeight >= dbRange) {
			draw(6, 4);
		} else {
			draw(6, 8);
		}
		void draw(int unit, int steps) {
			for (var db = dbMax; db >= dbMin; --db) {
				if (db % (unit*steps) == 0) {
					var py = DbToY(db - dbMax);
					GChartB.DrawLine(PLevelMajor, 0, py, ChartF.Width, py);
				} else if (db % steps == 0) {
					var py = DbToY(db - dbMax);
					GChartB.DrawLine(PLevelMinor, 0, py, ChartF.Width, py);
				}
			}
			var textSize = GChartB.MeasureString("-12dB", FONT);
			var textArea = LevelGaugeOffset;
			textArea.Height = textSize.Height;
			var textTop = (int)(textSize.Height * 0.5);
			var stringFormat = new StringFormat {
				Alignment = StringAlignment.Center
			};
			for (var db = dbMax; db >= dbMin; --db) {
				if (db % (unit*steps) == 0) {
					var py = DbToY(db - dbMax);
					if (py < textTop) {
						py = textTop;
					}
					GChartB.TranslateTransform(0, py);
					GChartB.DrawString($"{db}dB", FONT, Brushes.Yellow, textArea, stringFormat);
					GChartB.TranslateTransform(0, -py);
				}
			}
		}
	}

	private void DrawFreqGauge() {
		var shift = -1 - KeyShift * HALFTONE_DIV;
		var textWidth = GChartB.MeasureString("100", FONT).Width;
		var textArea = new RectangleF(-textWidth * 0.5f, 2f, textWidth, KeyboardHeight);
		var stringFormat = new StringFormat
		{
			Alignment = StringAlignment.Center,
			LineAlignment = StringAlignment.Center
		};
		for (var unit = 1; unit <= 10000; unit *= 10) {
			for (var i = 1; i < 10; i++) {
				var hz = i * unit;
				var bank = shift + Math.Log(hz / MinFreq, 2.0) * OCT_DIV;
				if (bank < 0) {
					continue;
				}
				if (bank >= BankCount) {
					break;
				}
				var px = LabelWidth + (float)(GraphWidth * bank / BankCount);
				if (i == 1) {
					GChartB.DrawLine(PFreqMajor, px, 0, px, ChartF.Height);
					GScrollB.DrawLine(PFreqMajor, px, 0, px, ScrollF.Height);
				} else {
					GChartB.DrawLine(PFreqMinor, px, 0, px, ChartF.Height);
					GScrollB.DrawLine(PFreqMinor, px, 0, px, ScrollF.Height);
				}
				if (i == 1 || i == 5) {
					GChartB.TranslateTransform(px, GraphHeight);
					var label = hz < 1000 ? $"{hz}" : $"{hz * 0.001}k";
					GChartB.DrawString(label, FONT, Brushes.LightGray, textArea, stringFormat);
					GChartB.TranslateTransform(-px, -GraphHeight);
				}
			}
		}
	}

	private void DrawPianoRoll(int noteCount) {
		var keyDWidth = (double)GraphWidth / noteCount;
		for (int n = 0; n < noteCount; n++) {
			var x0 = (float)(n * keyDWidth);
			var x1 = (float)((n + 1) * keyDWidth);
			var keyWidth = x1 - x0 + 1;
			var px = x0 + LabelWidth;
			var note = (n + KeyShift + 24) % 12;
			switch (note) {
			case 0:
				GChartB.FillRectangle(PWhiteKey.Brush, px, 0, keyWidth, ChartF.Height);
				GChartB.DrawLine(POctBorder, px, 0, px, ChartF.Height);
				break;
			case 2:
			case 4:
			case 7:
			case 9:
			case 11:
				GChartB.FillRectangle(PWhiteKey.Brush, px, 0, keyWidth, ChartF.Height);
				break;
			case 5:
				GChartB.FillRectangle(PWhiteKey.Brush, px, 0, keyWidth, ChartF.Height);
				GChartB.DrawLine(PKeyBorder, px, 0, px, ChartF.Height);
				break;
			default:
				GChartB.FillRectangle(PBlackKey.Brush, px, 0, keyWidth, ChartF.Height);
				break;
			}
		}
		var textWidth = GChartB.MeasureString("10", FONT).Width;
		var textArea = new RectangleF(-2f, 2f, textWidth, KeyboardHeight);
		var stringFormat = new StringFormat
		{
			Alignment = StringAlignment.Near,
			LineAlignment = StringAlignment.Center
		};
		for (int n = -12; n < noteCount + 12; n += 12) {
			var note = n - KeyShift;
			if (note < 0) {
				continue;
			}
			var x = (float)(note * keyDWidth);
			var px = x + LabelWidth;
			GChartB.TranslateTransform(px, GraphHeight);
			GChartB.DrawString($"{n / 12}", FONT, Brushes.LightGray, textArea, stringFormat);
			GChartB.TranslateTransform(-px, -GraphHeight);
		}
	}

	private float DbToY(float db) {
		return Math.Clamp(db, DisplayRangeDb, 0) * GraphHeight / DisplayRangeDb;
	}

	private static float GetdB(float linear) {
		const float C_ofs = 24.0f;
		const float C_input = 15.8489319f; // 10^(C_ofs/20)
		const float C_dB = 8.685889638f; //20/ln(10)
		const float K_num3 = C_dB * 160.0f / 6.0f;
		const float K_num4 = C_dB * 25.0f / 6.0f;
		const float K_den2 = 36.0f;
		const float K_den3 = 16.0f;
		linear = linear < LimitMinAmp ? LimitMinAmp : linear;
		var t1 = C_input * linear;
		var t2 = t1 * t1;
		var t3 = t2 * t1;
		var t4 = t3 * t1;
		var num = K_num3 * (t3 - t1) + K_num4 * (t4 - 1.0f);
		var den = K_den2 * t2 + K_den3 * (t3 + t1) + t4 + 1.0f;
		return num / den - C_ofs;
	}

	private static void Interp(double[] dbArray, int dataLen, double dbMin = -100, double dbRange = 100, double smooth = 0.5) {
		double curent = 0;
		double delta;
		var slope = (int)(smooth * dataLen);
		int prevI = 0;
		for (int i = 0; i < dataLen; i++) {
			var db = dbArray[i];
			if (db < dbMin) {
				dbArray[i] = dbMin;
				continue;
			}
			if (prevI == 0) {
				prevI = Math.Max(0, i - slope / 2);
			}
			var len = i - prevI + 1;
			var halfLen = len / 2 + 1;
			var weight = 0.5 - Math.Min(0.5, (double)len / slope);
			var target = (db - dbMin) / dbRange;
			var middle = weight * (target + curent);
			var middleI = prevI + halfLen;
			delta = (middle - curent) / halfLen;
			for (int j = prevI; j < middleI; j++) {
				dbArray[j] = curent * dbRange + dbMin;
				curent += delta;
			}
			delta = (target - curent) / halfLen;
			for (int j = middleI; j < i; j++) {
				dbArray[j] = curent * dbRange + dbMin;
				curent += delta;
			}
			prevI = i;
		}
		delta = -4 * curent / slope;
		for (int i = prevI; i < dbArray.Length; i++) {
			dbArray[i] = curent * dbRange + dbMin;
			curent += delta;
			curent = Math.Max(0, curent);
		}
	}
}
