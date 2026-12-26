// Borrowed from SuperUI-ARPG: godot/shaders/interior_cut.gdshaderinc (FPS-LAW PIPE-02).
// Local roof / camera-side cuts adapted from MSUIClient Engine/WorldCut.cs.
// Y is up here. The floor under the player is a collision-derived plane.
global uniform vec4 wow_cut_feet; // xyz feet; w: -1 disabled, 0 outdoors, 1 building, 2 underground
global uniform vec4 wow_cut_floor;
global uniform sampler2D wow_cut_floor_map;
global uniform sampler2D wow_cut_reveal_map : filter_linear, repeat_disable;
global uniform vec4 wow_cut_floor_grid;
global uniform vec4 wow_cut_view; // xyz camera forward; w chest depth + slack
global uniform vec3 wow_cut_camera;
global uniform float wow_cut_height;
global uniform mat4 wow_cut_to_local;
global uniform vec3 wow_cut_min;
global uniform vec3 wow_cut_max;
global uniform bool wow_cut_debug;
global uniform bool wow_cut_bypass;
global uniform int wow_cut_style;

vec4 cut_support_at(vec2 point) {
    if(wow_cut_floor_grid.w<0.5)return vec4(0.0);
    vec2 dimensions=vec2(textureSize(wow_cut_floor_map,0));
    vec2 cell=(point-wow_cut_floor_grid.xy)/wow_cut_floor_grid.z+(dimensions-vec2(1.0))*0.5;
    if(any(lessThan(cell,vec2(0.0))) || any(greaterThanEqual(cell,dimensions)))return vec4(0.0);
    if(wow_cut_style==5)return texture(wow_cut_reveal_map,(cell+vec2(0.5))/dimensions);
    if(wow_cut_style==6)return texture(wow_cut_floor_map,(cell+vec2(0.5))/dimensions);
    return texture(wow_cut_floor_map,(round(cell)+vec2(0.5))/dimensions);
}

bool cut_in_occupied_volume(vec3 point) {
    vec3 local = (wow_cut_to_local * vec4(point, 1.0)).xyz;
    return wow_cut_feet.w > 0.5 && all(greaterThanEqual(local.xz, wow_cut_min.xz))
        && all(lessThanEqual(local.xz, wow_cut_max.xz));
}

bool cut_preserves_floor(vec3 point, vec3 normal) {
    vec2 planar = point.xz - wow_cut_feet.xz;
    if (wow_cut_floor_grid.w > 0.5) {
        vec2 dimensions = vec2(textureSize(wow_cut_floor_map, 0));
        vec2 cell = round((point.xz - wow_cut_floor_grid.xy) / wow_cut_floor_grid.z) + (dimensions - vec2(1.0)) * 0.5;
        if (all(greaterThanEqual(cell, vec2(0.0))) && all(lessThan(cell, dimensions))) {
            vec4 floor_plane = texture(wow_cut_floor_map, (cell + vec2(0.5)) / dimensions);
            if (floor_plane.y > 0.6) {
                float above_floor = dot(vec4(point, 1.0), floor_plane) / floor_plane.y;
                // Keep the support surface and a one-yard wall plinth, even
                // where continuous ground rises above the player's head plane.
                if (above_floor >= -0.8 && above_floor <= 1.15) return true;
            }
        }
    }
    // A floor triangle can straddle a support-cell edge or narrow bridge curb.
    // Certify its upward face against neighbouring planes instead of punching
    // a grid-shaped hole in that same continuous surface.
    if(normal.y>0.55 && wow_cut_floor_grid.w>0.5) {
        vec2 dimensions=vec2(textureSize(wow_cut_floor_map,0));
        vec2 cell=(point.xz-wow_cut_floor_grid.xy)/wow_cut_floor_grid.z+(dimensions-vec2(1.0))*0.5;
        for(int y=0;y<2;y++)for(int x=0;x<2;x++) {
            vec2 sample_cell=floor(cell)+vec2(float(x),float(y));
            if(any(lessThan(sample_cell,vec2(0.0))) || any(greaterThanEqual(sample_cell,dimensions)))continue;
            vec4 plane=texture(wow_cut_floor_map,(sample_cell+vec2(0.5))/dimensions);
            if(plane.y>0.6) {
                float above=dot(vec4(point,1.0),plane)/plane.y;
                if(above>=-0.8 && above<=1.15)return true;
            }
        }
    }
    return false;
}
bool cut_roof(vec3 point, vec3 normal) {
    return wow_cut_feet.w > 0.5 && point.y > wow_cut_feet.y + wow_cut_height
        && !cut_preserves_floor(point, normal);
}
bool cut_near_wall(vec3 point, vec3 normal) {
    return false;
}
bool cut_sight(vec3 point, vec3 normal) {
    if(wow_cut_style>0) {
        if(wow_cut_feet.w < -0.5 || cut_preserves_floor(point,normal))return false;
        if(wow_cut_style==6) {
            // Classify an entire vertical column from the floor behind it.
            // This produces a wall section, never stacked holes or floating
            // fragments as a roof projects past the edge of a room.
            if(point.y<=wow_cut_feet.y+1.5)return false;
            vec2 away=normalize(wow_cut_feet.xz-wow_cut_camera.xz);
            float foreground=-dot(point.xz-wow_cut_feet.xz,away);
            // The near side of the scene is a continuous low section. Leaving
            // unconnected facade columns here can fill a screen edge with the
            // back of a building while the hero stands against a room wall.
            if(foreground>3.0)return true;
            // Exterior background buildings and trees keep their silhouettes.
            if(foreground < -6.0 && !cut_in_occupied_volume(point))return false;
            vec4 support=cut_support_at(point.xz+away*4.0);
            if(support.y<0.3)support=cut_support_at(point.xz+away*8.0);
            if(support.y<0.3)support=cut_support_at(point.xz+away*12.0);
            if(support.y<0.3)support=cut_support_at(point.xz+away*max(0.0,foreground-1.0));
            return support.y>=0.3;
        }
        if(wow_cut_style>=4) {
            // Project the source walking footprint toward the camera. A wall
            // beside the road stays intact; a wall hiding that road is sectioned.
            // Unlike a hero bubble, the reveal follows the whole playable floor.
            vec3 ray=point-wow_cut_camera;
            if(ray.y>=-0.001)return false;
            if(wow_cut_style==5 && dot(point.xz-wow_cut_feet.xz,normalize(wow_cut_camera.xz-wow_cut_feet.xz))>3.0 && point.y>wow_cut_feet.y+1.5)return true;
            float t=(wow_cut_feet.y-wow_cut_camera.y)/ray.y;
            vec3 floor_point=wow_cut_camera+ray*t;
            vec4 plane=cut_support_at(floor_point.xz);
            if(plane.y<0.6)return false;
            float denominator=dot(plane.xyz,ray);
            if(abs(denominator)<0.001)return false;
            t=-(dot(plane.xyz,wow_cut_camera)+plane.w)/denominator;
            floor_point=wow_cut_camera+ray*t;
            plane=cut_support_at(floor_point.xz);
            return plane.y>0.6 && t>1.0 && dot(vec4(point,1.0),plane)/plane.y>1.5;
        }
        vec2 toward_camera=normalize(wow_cut_camera.xz-wow_cut_feet.xz);
        vec2 relative=point.xz-wow_cut_feet.xz;
        float depth=-dot(relative,toward_camera);
        float across=abs(dot(relative,vec2(toward_camera.y,-toward_camera.x)));
        // A broad architectural section, not a tunnel aimed at the character.
        // Its outer bounds are beyond the normal view; background architecture
        // rises away from the readable foreground in the stepped-section trial.
        if(across>64.0 || depth>64.0)return false;
        float height=wow_cut_feet.y+1.5;
        if(wow_cut_style==2)height+=max(0.0,depth-9.0)*1.8;
        if(wow_cut_style==3) {
            vec2 dimensions=vec2(textureSize(wow_cut_floor_map,0));
            vec2 cell=round((point.xz-wow_cut_floor_grid.xy)/wow_cut_floor_grid.z)+(dimensions-vec2(1.0))*0.5;
            if(wow_cut_floor_grid.w<0.5 || any(lessThan(cell,vec2(0.0))) || any(greaterThanEqual(cell,dimensions)))return false;
            vec4 plane=texture(wow_cut_floor_map,(cell+vec2(0.5))/dimensions);
            if(plane.y<0.6)return false;
            height=-(plane.x*point.x+plane.z*point.z+plane.w)/plane.y+1.5;
        }
        return point.y>height;
    }
    // Outdoor objects keep their full silhouette except for a narrow camera
    // obstruction bubble. Do not carve the ground or its low wall base.
    if (wow_cut_feet.w < -0.5 || point.y <= wow_cut_feet.y + 1.15 || cut_preserves_floor(point, normal)) return false;
    if (wow_cut_feet.w > 0.5 && cut_in_occupied_volume(point)) return false;
    vec3 target=wow_cut_feet.xyz+vec3(0.0,1.2,0.0);
    vec3 axis=target-wow_cut_camera;
    float t=dot(point-wow_cut_camera,axis)/max(dot(axis,axis),0.0001);
    if(t<0.0 || t>=0.985)return false;
    float radius=mix(3.0,0.7,t);
    return length(point-(wow_cut_camera+axis*t))<radius;
}
