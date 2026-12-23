shader_type canvas_item;
render_mode unshaded, blend_disabled;

// The two transparent subviewports have already been composited over black.
// Combine their premultiplied colors with the opaque terrain in one sample
// pass. Labels stay in front of units, while live orders and the HUD retain
// their independent canvas layers above this surface.
uniform sampler2D forces : filter_linear, repeat_disable;
uniform sampler2D chart : filter_nearest, repeat_disable;
uniform bool has_forces;
uniform bool has_chart;
uniform vec4 terrain_window;
uniform vec4 chart_window;

void fragment() {
    vec3 page = texture(TEXTURE, terrain_window.xy + UV * terrain_window.zw).rgb;
    if (has_forces) {
        vec4 moving = texture(forces, UV);
        page = moving.rgb + page * (1.0 - moving.a);
    }
    if (has_chart) {
        vec4 ink = texture(chart, chart_window.xy + UV * chart_window.zw);
        page = ink.rgb + page * (1.0 - ink.a);
    }
    COLOR = vec4(page, 1.0);
}
