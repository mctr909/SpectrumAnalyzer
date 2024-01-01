using System.Runtime.InteropServices;

namespace SignalProcess;

public class Spectrum : BaseSpectrum {
	private const float DENORMAL2 = 1e-12f;
	private const double BANDWIDTH_MIN = 1.0 / HALFTONE_DIV;
	private const double BANDWIDTH_MAX = 5.0;
	private const double BANDWIDTH_TRANSITION = 92.0;
	private const double BANDWIDTH_SCALE = BANDWIDTH_MAX - BANDWIDTH_MIN;
	private const double BANDWIDTH_TRANSITION_SCALE = 2.0 / (BANDWIDTH_TRANSITION * HALFTONE_DIV);

	[StructLayout(LayoutKind.Sequential)]
	private struct BPF {
		public float Lx_1;
		public float Lx_2;
		public float Rx_1;
		public float Rx_2;
		public float Ve_1;
		public float Ve_2;
		public float R_0;
		public float R_12;
		public float P_Norm2;
		public float Damp;
	}

	private readonly BPF[] BPFs = new BPF[BankCount];

	public Spectrum(int sampleRate) : base(sampleRate) {
		for (int ixB = 0; ixB < BankCount; ixB++) {
			var dix = BANDWIDTH_TRANSITION_SCALE * ixB;
			var bw = BANDWIDTH_SCALE * Math.Exp(-dix * dix);
			var bwh = (BANDWIDTH_MIN + bw) / 24.0;
			var f0 = MinFreq * Math.Pow(2.0, (double)ixB / OCT_DIV);
			var omega = 2.0 * Math.PI * f0;
			var zeta = 0.5 * (Math.Pow(2.0, bwh) - Math.Pow(2.0, -bwh));
			var deltaTime = 1.0 / sampleRate;
			{
				/*
				$$\begin{aligned}
					&e_ie_j + e_je_i = 0\quad (i \neq j) \\
					&e_1^2 = e_2^2 = -1 \\
					&I = e_1e_2
				\end{aligned}$$
				$$\begin{aligned}
					&\omega,\zeta \in \mathbb{R} \\
					&d = \sqrt{1 - \zeta^2} \\
					&v_e = \frac{1}{\omega}\left(\zeta e_1 + d e_2\right) \\
					&P_{BPF} = -2\omega\zeta\left(1 + \frac{\zeta}{d}I\right) \\
					&R = e^{\left(-\zeta + d I\right)\omega\Delta t}
				\end{aligned}$$
				$$\begin{aligned}
					&s_n,x_{n,1},x_{n,2} \in \mathbb{R} \\
					&v_s = s_n v_e \\
					&x_n = x_{n,1}e_1 + x_{n,2}e_2 \\
					&x_{n+1} = R\left(x_n + v_s\right) - v_s \\
					&y_{n+1} = P_{BPF} x_{n+1}
				\end{aligned}$$
				*/
				ref var b = ref BPFs[ixB];
				var d = Math.Sqrt(1.0 - zeta * zeta);
				var p_0 = (float)(-2.0 * omega * zeta);
				var p_12 = (float)(-2.0 * omega * zeta * zeta / d);
				var scale = Math.Exp(-zeta * omega * deltaTime);
				var theta = d * omega * deltaTime;
				b.Ve_1 = (float)(zeta / omega);
				b.Ve_2 = (float)(d / omega);
				b.P_Norm2 = p_0 * p_0 + p_12 * p_12;
				b.R_0 = (float)(scale * Math.Cos(theta));
				b.R_12 = (float)(scale * Math.Sin(theta));
				b.Damp = (float)(1.0 - Math.Exp(-f0 * deltaTime));
			}
		}
	}

	/// <inheritdoc/>
	protected unsafe override void Calc(float* pInput, int sampleCount) {
		var pWaveTerm = pInput + sampleCount * 2;
		float lx_1, lx_2;
		float rx_1, rx_2;
		float ve_1, ve_2;
		float r_0, r_12;
		float p_norm2;
		float damp;
		float vs_1, vs_2;
		float vt_1, vt_2;
		float meanSquareL, meanSquareR;
		for (int ixB = 0; ixB < BankCount; ixB++) {
			// レジスタへ移送
			ref var bpf = ref BPFs[ixB];
			lx_1 = bpf.Lx_1; lx_2 = bpf.Lx_2;
			rx_1 = bpf.Rx_1; rx_2 = bpf.Rx_2;
			ve_1 = bpf.Ve_1; ve_2 = bpf.Ve_2;
			r_0 = bpf.R_0; r_12 = bpf.R_12;
			p_norm2 = bpf.P_Norm2;
			damp = bpf.Damp;
			ref var bank = ref Banks[ixB];
			meanSquareL = bank.MeanSquareL;
			meanSquareR = bank.MeanSquareR;
			// デノーマル対策
			lx_1 = (lx_1 * lx_1 < DENORMAL2) ? 0.0f : lx_1;
			lx_2 = (lx_2 * lx_2 < DENORMAL2) ? 0.0f : lx_2;
			rx_1 = (rx_1 * rx_1 < DENORMAL2) ? 0.0f : rx_1;
			rx_2 = (rx_2 * rx_2 < DENORMAL2) ? 0.0f : rx_2;
			for (var pWave = pInput; pWave < pWaveTerm; pWave += 2) {
				// 状態更新(左)
				vs_1 = pWave[0];
				vs_2 = vs_1;
				vs_1 *= ve_1;
				vs_2 *= ve_2;
				vt_1 = lx_1 + vs_1;
				vt_2 = lx_2 + vs_2;
				lx_1 = r_0 * vt_1 - r_12 * vt_2 - vs_1;
				lx_2 = r_12 * vt_1 + r_0 * vt_2 - vs_2;
				// BPF出力振幅の2乗
				vt_1 = lx_1 * lx_1 + lx_2 * lx_2;
				vt_1 = vt_1 * p_norm2 - meanSquareL;
				meanSquareL += vt_1 * damp;
				// 状態更新(右)
				vs_1 = pWave[1];
				vs_2 = vs_1;
				vs_1 *= ve_1;
				vs_2 *= ve_2;
				vt_1 = rx_1 + vs_1;
				vt_2 = rx_2 + vs_2;
				rx_1 = r_0 * vt_1 - r_12 * vt_2 - vs_1;
				rx_2 = r_12 * vt_1 + r_0 * vt_2 - vs_2;
				// BPF出力振幅の2乗
				vt_1 = rx_1 * rx_1 + rx_2 * rx_2;
				vt_1 = vt_1 * p_norm2 - meanSquareR;
				meanSquareR += vt_1 * damp;
			}
			// 状態変数の更新
			bpf.Lx_1 = lx_1; bpf.Lx_2 = lx_2;
			bpf.Rx_1 = rx_1; bpf.Rx_2 = rx_2;
			bank.MeanSquareL = meanSquareL;
			bank.MeanSquareR = meanSquareR;
		}
	}
}
