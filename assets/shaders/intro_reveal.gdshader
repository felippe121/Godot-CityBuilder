shader_type canvas_item;

// Revelação por limite de UV: cada camada aparece conforme "progress" cresce.
// 0 = radial a partir de Antares; 1 = esquerda para direita; 2 = faixas horizontais a partir de Antares.
uniform int reveal_mode = 0;
uniform float progress : hint_range(0.0, 1.1) = 0.0;
uniform float edge_softness = 0.015;
// Centro de Antares no canvas 1254 x 1254: (498.5, 561).
uniform vec2 antares_uv = vec2(0.39752, 0.44737);

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	float d;
	if (reveal_mode == 0) {
		d = distance(UV, antares_uv) / 0.85;
	} else if (reveal_mode == 1) {
		d = UV.x;
	} else {
		d = abs(UV.x - antares_uv.x) / 0.61;
	}
	float m = 1.0 - smoothstep(progress - edge_softness, progress + edge_softness, d);
	COLOR = vec4(tex.rgb, tex.a * m);
}
