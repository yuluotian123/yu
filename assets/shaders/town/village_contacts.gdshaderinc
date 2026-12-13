// The indoor planks and the path are painted surfaces, so contact is applied
// here alongside the player's atlas projection, before grading and bloom.
uniform vec2 residents[4];
uniform int resident_count = 0;
float resident_contact(vec2 p) {
 float light=1.;
 for(int i=0;i<resident_count;i++){
  vec2 r=(p-residents[i])*vec2(3.26,5.79);
  light*=1.-.49*exp(-dot(r,r));
 }
 return light;
}
