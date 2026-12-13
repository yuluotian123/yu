float brush(vec2 p){return texture(patterns,p/256.).r;}
float fbm(vec2 p){return .53*brush(p)+.29*brush(2.7*p)+.18*brush(6.3*p);}
float through_window(vec3 p){
 // Project the actual mullions onto every inward-facing surface.
 float z=p.z+bounds.y-.207;
 vec2 v=vec2(p.x+.39*z,p.y+.605*z);
 float e=clamp(.021+.018*z,.018,.107);
 float mask=smoothstep(.832-e,.875+e,v.y)*(1.-smoothstep(.707-e,.73+e,length(vec2(v.x,max(0.,v.y-1.63)))));
 float sash=min(abs(abs(v.x)-.256),abs(v.y-1.253));
 float frame=smoothstep(.012-e,.045+e,min(sash,abs(v.y-1.64)));
 float b=fbm(v*9.+vec2(sin(TIME*.45)*.13,0.));
 return mask*(.16+.84*frame)*(.38+.62*smoothstep(.26,.64,b));
}

float flame(){return .963+.047*sin(7.*TIME)+.043*sin(11.8*TIME+1.25)+.025*cos(TIME*19.12);}
