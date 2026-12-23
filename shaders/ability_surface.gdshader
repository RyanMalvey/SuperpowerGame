shader_type spatial;
render_mode diffuse_burley;
uniform vec4 base_color : source_color = vec4(0.3, 0.4, 0.5, 1.0);
varying vec3 local_position;
void vertex() { local_position=VERTEX; }
void fragment() {
    vec3 cell=floor(local_position*7.0);
    float grain=fract(sin(dot(cell,vec3(12.9898,78.233,39.425)))*43758.5453);
    vec3 grid=abs(fract(local_position*2.5)-0.5);
    float seam=1.0-smoothstep(0.46,0.495,max(grid.x,max(grid.y,grid.z)));
    ALBEDO=base_color.rgb*(0.8+grain*0.25)*(0.75+seam*0.25);
    ROUGHNESS=0.85;
    float rim=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),3.0);
    EMISSION=base_color.rgb*rim*0.25;
}
