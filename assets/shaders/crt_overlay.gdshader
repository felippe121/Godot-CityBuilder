shader_type canvas_item;

// Tratamento de tela CRT (não faz parte dos assets): linhas discretas e queda suave nas bordas.
uniform float scanline_strength = 0.10;
uniform float vignette_strength = 0.40;
uniform float rows = 180.0;

void fragment() {
	float scan = mod(floor(SCREEN_UV.y * rows), 2.0);
	vec2 c = SCREEN_UV - vec2(0.5);
	float vig = smoothstep(0.35, 0.80, length(c * vec2(1.0, 1.15)));
	float a = scan * scanline_strength + vig * vignette_strength;
	COLOR = vec4(0.0, 0.0, 0.0, a);
}
