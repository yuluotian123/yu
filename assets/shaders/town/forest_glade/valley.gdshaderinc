uniform sampler2D lake_reflection : filter_linear, repeat_disable, hint_default_black;
const vec2 LIP_AXIS=vec2(.73,.6834);
const vec2 IMPACT=vec2(17.87,-20.93);

// Suspended spray clings to the rock steps and drifts just above the pool.
float splash_mist(vec3 p){
 vec2 q=p.xz-IMPACT;
 vec2 local=vec2(dot(q,LIP_AXIS),dot(q,vec2(-LIP_AXIS.y,LIP_AXIS.x)));
 vec3 bottom=vec3(local*vec2(.41,.76),1.43*(p.y+.21));
 vec3 shelf=vec3((local+vec2(.54,.96))*vec2(.74,1.1),2.7*(p.y-1.22));
 float d=min(dot(bottom,bottom),dot(shelf,shelf));
 if(d>2.4)return 0.;
 vec2 uv=vec2(local.x,p.y+.41*local.y);
 float steam=noiseAt(uv*2.67-vec2(.38,.68)*time);
 return (1.-smoothstep(.08,1.94,d+.42*steam))*(.27+.24*steam);
}

// The cross-section follows the lip. Along the sheet t measures flight time,
// so a patch of white water accelerates as it travels down the parabola.
vec3 falling_water(vec3 p, vec3 flow, float sun){
 float u=dot(p.xz,LIP_AXIS);
 float t=flow.g;
 float edge=abs(2.*flow.r-1.);
 float down=t-time*(1.08+.31*flow.b);
 float bend=noiseAt(vec2(3.3*u,down*3.1));
 float lane=u+.12*bend+.072*sin(4.*u+2.3*t);
 float broad=noiseAt(vec2(lane*4.3,down*3.5));
 float streak=noiseAt(vec2(lane*17.3,down*7.5));
 float fleck=noiseAt(vec2(lane*23.2,down*29.));
 float air=.48*broad+.28*streak+.24*fleck;
 float split=smoothstep(.48,1.,t);
 if(edge+.25*split+.31*(.56-air)>1.04 || air+.45*flow.b<.20+.29*split) discard;
 float lip=1.-smoothstep(.035,.23,t);
 float impact=smoothstep(.68,.98,t);
 float white=smoothstep(.36,.88,air+.15*flow.b+.19*impact+.093*lip-.17*edge);
 vec3 rock=vec3(.111,.27,.287);
 vec3 water=mix(rock,vec3(.37,.668,.696),.31*flow.b+.78*broad);
 vec3 foam=mix(vec3(.63,.814,.828),vec3(.925,.993,.965),streak);
 vec3 color=mix(water,foam,white);
 color*=.87+.095*sun+.063*lip+.096*impact;
 return color;
}

// Long waves carry reflected silhouettes. Shorter, crossing capillary waves
// catch the light. Filter the fine component towards a grazing view.
vec2 lake_slope(vec2 v, vec2 impact, float radius){
 float footprint=max(length(dFdx(v)),length(dFdy(v)));
 float fine=1.-smoothstep(.046,.205,footprint);
 float phase=noiseAt(v*.79-time*vec2(.14,.19))*4.1;
 vec2 slope=vec2(.48,.88)*sin(dot(v,vec2(2.3,4.16))+phase-time*1.83)
           +vec2(-.63,.53)*sin(dot(v,vec2(-6.1,5.2))-time*2.29+.64*phase)
           +vec2(-.44,.62)*sin(dot(v,vec2(-10.,14.7))-time*3.12+phase)*fine;
 float ring=sin(radius*10.8-4.51*time+phase*.45);
 slope+=ring*(1.-smoothstep(.9,5.3,radius))*impact/max(.12,radius);
 return slope*(1.+.26*cloud)+rain_ripple_sample(v)*12.;
}

vec3 valley_color(int id,vec3 p,vec3 raw,vec3 eye,float sun,vec2 screen,vec2 right){
 vec3 daylight=mix(vec3(1.),vec3(.63,.73,.83),cloud)*sky_light;
 vec3 tint=mix(daylight,vec3(.155,.27,.445)*(.72+.43*moon),night);
 if(id==16 || id==17){
  float grain=noiseAt(p.xy*1.3+p.z*.41);
  vec3 ridge=raw*(.89+.14*grain+.14*sun);
  ridge=mix(ridge,vec3(.66,.84,.85),.51*weather_snow*smoothstep(.25,.86,grain));
  return ridge*tint;
 }
 if(id==19){
  vec3 foam=falling_water(p,raw,sun);
  return foam*tint+foam*foam*night*(.45+.55*moon)*vec3(.18,.25,.32);
 }
 if(id==20)return mix(vec3(.45,.721,.739),vec3(.919,.991,.963),raw.r)*tint;

 vec2 v=p.xz;
 vec3 view=normalize(eye-p);
 vec2 impact=v-IMPACT;
 float radius=length(impact);
 vec2 slope=lake_slope(v,impact,radius);
 vec2 axis=LIP_AXIS;
 vec2 flow=vec2(dot(axis,v),dot(vec2(-axis.y,axis.x),v));
 float waviness=noiseAt(flow*vec2(2.8,15.3)+.42*slope-time*vec2(.12,1.05));
 float roll=noiseAt(v*1.04+.21*slope+vec2(.09,-.22)*time);
 // R stores depth below the reed bed. G is the distance to rock at the waterline.
 float bank=min(raw.r,raw.g);
 float shallow=1.-smoothstep(.05,.92,bank+.24*(roll-.5));
 float silt=noiseAt(v*4.9+.09*slope);
 vec3 pool=mix(vec3(.034,.174,.228),vec3(.061,.477,.487),.14+.39*roll+.46*sun);
 vec3 bed=mix(vec3(.109,.341,.274),vec3(.467,.702,.497),.43*silt+.52*sun);
 pool=mix(pool,bed,shallow);
 pool*=.64+.36*smoothstep(.03,.37,bank);
 vec3 sky=mix(vec3(.628,.831,.882),vec3(1.,.618,.317),twilight)*tint;
 vec2 warp=vec2(dot(slope,right),dot(slope,view.xz));
 warp.y+=1.32*(waviness-.5);
 vec2 offset=warp*vec2(.0046,.0142)*(.42+.58*smoothstep(.03,.42,bank));
 vec2 uv=vec2(screen.x,1.-screen.y)+offset;
 vec4 mirror=textureLod(lake_reflection,uv,0.);
 vec3 reflected=mix(sky,mirror.rgb,mirror.a);
 if(textureSize(lake_reflection,0).x<8)reflected=sky;
 float grazing=1.-clamp(dot(view,normalize(vec3(slope.x*.058,1.,slope.y*.058))),0.,1.);
 float fresnel=(.27+.601*pow(grazing,2.2))*(1.-shallow*.23);
 vec3 c=mix(pool*tint,reflected*vec3(.84,.982,1.03),fresnel);
 c+=vec3(.085,.204,.212)*tint*(.22*sun+.32*roll);

 // A broken foam seam follows submerged rocks and the three landing zones.
 vec2 local=vec2(dot(impact,axis),dot(impact,vec2(-axis.y,axis.x)));
 float left=length((local-vec2(-.59,.48))*vec2(.68,1.41));
 float right_fan=length((local-vec2(1.13,.22))*vec2(.98,1.68));
 float landing=min(left,right_fan);
 float froth=noiseAt(v*5.2+.32*slope-vec2(-.86,1.12)*time);
 float foam=1.-smoothstep(.43,1.25,landing+(.5-froth)*.92);
 foam*=.64+.36*smoothstep(.13,.63,.34*waviness+.66*froth);
 float wake=1.-smoothstep(.5,3.95,radius);
 float crest=.5+.5*sin(13.1*radius-5.2*time+roll*4.6);
 foam=max(foam,smoothstep(.55,.87,waviness*.49+crest*.34+froth*.25)*wake);
 float seam=(1.-smoothstep(.003,.17,abs(bank-.12+.08*(roll-.5))))*smoothstep(.39,.92,froth);
 foam=max(foam,seam*.72);
 c=mix(c,vec3(.742,.888,.893)*tint,foam*.94);
 float sparkle=smoothstep(.75,.94,waviness*.65+.23*roll+.14*warp.y);
 c+=mix(vec3(1.,.96,.72),vec3(1.,.64,.34),twilight)*sparkle*sun*(1.-night)*.83;
 return c;
}
