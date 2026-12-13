// Positive weights are whole-object fades from the seven camera probes.
// A negative weight denotes scattered plants baked together in a single mesh.
instance uniform float foreground : instance_index(0) = 0.;

float reveal(vec3 p,vec3 eye,vec3 feet){
 vec3 view=feet+vec3(0.,.81,0.)-eye;
 vec3 ray=p-eye;
 float focus=length(view);
 vec3 fwd=view/max(.01,focus);
 float depth=dot(ray,fwd);
 vec3 projected=ray*(focus/max(.01,depth))-view;
 float width=length(projected*vec3(.82,.69,.82));
 if(foreground>0.){
  float edge=smoothstep(.49,4.6,width);
  float foot=1.-smoothstep(.04,.72,p.y);
  float ghost=mix(.957,.79,edge)-.44*foot;
  float near_camera=1.-smoothstep(1.9,4.4,depth);
  return foreground*mix(ghost,.9999,near_camera);
 }
 float base=smoothstep(.05,.42,p.y);
 float near_camera=1.-smoothstep(.81,2.12,depth);
 float opening=1.-smoothstep(.55,3.25,width);
 return max(near_camera,.988*opening)*smoothstep(.06,.41,focus-depth)*base;
}
