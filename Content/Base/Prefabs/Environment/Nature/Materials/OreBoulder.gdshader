shader_type spatial;

instance uniform vec4 rock_color : source_color = vec4(0.44, 0.45, 0.43, 1.0);
instance uniform vec4 ore_color : source_color = vec4(0.74, 0.46, 0.28, 1.0);
instance uniform float ore_coverage : hint_range(0.0, 1.0, 0.01) = 0.0;

void fragment() {
	bool inclusion = COLOR.b > 0.5;
	if (inclusion && (ore_coverage < COLOR.g || ore_coverage <= 0.0)) {
		discard;
	}
	vec3 pigment = inclusion ? ore_color.rgb : rock_color.rgb;
	ALBEDO = pigment * COLOR.r;
	ROUGHNESS = inclusion ? 0.69 : 0.94;
	SPECULAR = inclusion ? 0.28 : 0.19;
}
