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
	&\Omega = -\zeta + d I \\
	&R = e^{\Omega\omega\Delta t}
\end{aligned}$$
$$\begin{aligned}
	&s_n,x_{n,1},x_{n,2} \in \mathbb{R} \\
	&v_s = s_n v_e \\
	&x_n = x_{n,1}e_1 + x_{n,2}e_2 \\
	&x_{n+1} = R\left(x_n + v_s\right) - v_s \\
	&y_{n+1} = P_{BPF}x_{n+1}
\end{aligned}$$
