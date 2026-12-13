// Project a foreground pixel back onto the fixed-Y billboard. The atlas UV
// and the feet pivot are shared with the current animation's cast shadow.
// A chair or rail can hide the legs normally. Only the covered upper body
// receives a quiet amber silhouette, with the original prop still visible.
vec3 covered_actor(vec3 color,vec3 p,vec3 eye,vec3 feet,vec3 right,float daylight){
 if(frameUV.z<=0.)return color;
 vec3 forward=cross(right,vec3(0.,1.,0.));
 vec3 ray=eye-p;
 float d=dot(ray,forward);
 float gap=dot(p-feet,forward);
 if(gap<.004||d<.05)return color;
 vec3 delta=p-feet-ray*(gap/d);
 vec2 q=shadow_uv.xy+vec2(dot(delta,right),delta.y)*shadow_uv.zw;
 if(min(q.x,q.y)<.003||max(q.x,q.y)>.997||delta.y<.28)return color;
 vec2 uv=frameUV.xy+q*frameUV.zw;
 vec4 f=textureLod(fox,uv,0.);
 if(f.a<.5)return color;
 vec2 r=vec2(3.)/vec2(textureSize(fox,0));
 float edge=1.-min(min(textureLod(fox,uv-vec2(r.x,0.),0.).a,textureLod(fox,uv+vec2(r.x,0.),0.).a),
    min(textureLod(fox,uv-vec2(0.,r.y),0.).a,textureLod(fox,uv+vec2(0.,r.y),0.).a));
 float strength=smoothstep(.28,.83,delta.y)*smoothstep(.004,.096,gap);
 vec3 fill=mix(vec3(.89,.622,.302),vec3(1.,.799,.463),daylight);
 vec3 silhouette=mix(f.rgb*vec3(1.,.878,.70),fill,.24+.7*edge);
 return mix(color,silhouette,strength*(.55+.376*edge));
}
