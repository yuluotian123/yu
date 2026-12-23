'use strict'
// Offline source and atlas verification. Requires Node.js 20+, no npm modules.
const fs = require('node:fs')
const path = require('node:path')
const os = require('node:os')
const assert = require('node:assert/strict')
const {createHash} = require('node:crypto')
const {inflateSync} = require('node:zlib')
const {execFileSync} = require('node:child_process')
const {isDeepStrictEqual} = require('node:util')
const read = file => fs.readFileSync(file)
const sha = bytes => createHash('sha256').update(bytes).digest('hex')
const json = b => JSON.parse(b.toString('utf8').replace(/^\uFEFF/,''))
const tex = 'assets/textures/sprites/amber_fox_style_v2/greatsword_draw/'
const res = 'assets/resources/sprites/amber_fox_style_v2/greatsword_draw/'
const equal = (a,b,msg) => assert.ok(isDeepStrictEqual(a,b),msg)
function below(base,rel) {
  assert.ok(typeof rel==='string' && /^[\w./-]+$/.test(rel) && !rel.split('/').includes('..'),'invalid relative name')
  const p=path.resolve(base,rel)
  assert.ok(p.startsWith(path.resolve(base)+path.sep),'path outside archive')
  return p
}
function checked(file,expected) {
  const b=read(file)
  assert.equal(sha(b),expected,'SHA-256 '+path.basename(file))
  return b
}

// Return raw scanlines for RGBA8 sprite sheets or original RGB48 PNGs.
function png(bytes,rgba=true) {
  assert.equal(bytes.toString('hex',0,8),'89504e470d0a1a0a')
  const w=bytes.readUInt32BE(16),h=bytes.readUInt32BE(20),step=rgba?4:6
  assert.ok(w>0 && h>0 && w*h<=32000000)
  equal([bytes[24],bytes[25],bytes[28]],rgba?[8,6,0]:[16,2,0],'unexpected PNG format')
  const chunks=[]
  for(let p=8;p<bytes.length;) {
    const n=bytes.readUInt32BE(p)
    assert.ok(p+n+12<=bytes.length)
    if(bytes.toString('ascii',p+4,p+8)==='IDAT')chunks.push(bytes.subarray(p+8,p+8+n))
    p+=n+12
  }
  const stride=w*step, encoded=inflateSync(Buffer.concat(chunks),{maxOutputLength:h*(stride+1)})
  assert.equal(encoded.length,h*(stride+1))
  const pixels=Buffer.allocUnsafe(h*stride)
  for(let y=0;y<h;y++) {
    const filter=encoded[y*(stride+1)]
    assert.ok(filter<=4)
    for(let x=0,i=y*stride;x<stride;x++,i++) {
      const a=x>=step?pixels[i-step]:0, b=y?pixels[i-stride]:0, c=x>=step&&y?pixels[i-stride-step]:0
      let v=0
      if(filter===1)v=a
      if(filter===2)v=b
      if(filter===3)v=(a+b)>>1
      if(filter===4) {
        const da=Math.abs(b-c),db=Math.abs(a-c),dc=Math.abs(a+b-2*c)
        v=da<=db&&da<=dc?a:db<=dc?b:c
      }
      pixels[i]=v+encoded[i+y+1]
    }
  }
  return {w,h,pixels}
}

function sampleImage(image,f) {
  const [x,y,w,h]=f.source_rect,[left,top,scale,th]=f.sampling
  assert.ok(x>=0&&y>=0&&w>0&&h>0&&x+w<=image.w&&y+h<=image.h&&scale>0&&th>=0&&th<255)
  const [cutY,cutX]=f.sheet_exclude_from_xy || [image.h,image.w]
  const out=Buffer.alloc(640*640*4)
  for(let j=0;j<640;j++) {
    const v=Math.floor((j+.5-top)/scale)
    if(v<0||v>=h)continue
    for(let i=0;i<640;i++) {
      const u=Math.floor((i+.5-left)/scale)
      if(u<0||u>=w||(y+v>=cutY&&x+u>=cutX))continue
      const from=((y+v)*image.w+x+u)*4
      if(image.pixels[from+3]<=th)continue
      const to=(j*640+i)*4
      image.pixels.copy(out,to,from,from+3)
      out[to+3]=255
    }
  }
  return sha(out)
}

// Reproduce the single-sample matte from RGB48BE. No cleanup of character parts.
function sampleMovie(native,crop,f) {
  const [left,top,w,h,k]=crop,[dx,dy]=f.offset_px
  const [ox,oy]=f.sample_origin||[k>>1,k>>1]
  assert.equal(native.length,w*h*k*k*6)
  const plane=Buffer.allocUnsafe(native.length/2)
  for(let i=0;i<plane.length;i++)plane[i]=Math.round(native.readUInt16BE(i*2)/257)
  const out=Buffer.alloc(640*640*4)
  for(let j=0;j<h;j++)for(let i=0;i<w;i++) {
    let best=Infinity,pick=-1,count=0
    for(let v=0;v<k;v++)for(let u=0;u<k;u++) {
      const p=3*((j*k+v)*w*k+i*k+u)
      const r=plane[p],g=plane[p+1],b=plane[p+2],peak=Math.max(r,b)
      if(g>peak+29 || g>peak+16&&g>165&&r-b>26 || g>r+16&&g>b+40 || g>185&&r<144&&b<147)continue
      count++
      const cost=(u-ox)**2+(v-oy)**2+3*Math.max(0,g-peak-1)+Math.max(0,Math.min(g-b-20,g-r+6))
      if(cost<best){best=cost;pick=p}
    }
    if(count*2<k*k || best>49&&count<k*k)continue
    const x=left+dx+i,y=top+dy+j
    assert.ok(x>=0&&x<640&&y>=0&&y<640,'crop overflow '+f.pose)
    const q=4*(640*y+x)
    plane.copy(out,q,pick,pick+3)
    out[q+3]=255
  }
  const visited=new Uint8Array(640*640), indices=new Int32Array(640*640)
  const neighbours=[1,-1,639,640,641,-639,-640,-641]
  for(let p=0;p<visited.length;p++)if(out[p*4+3]&&!visited[p]){
    let size=1
    visited[p]=1
    indices[0]=p
    for(let j=0;j<size;j++)for(const d of neighbours) {
      const q=indices[j]+d
      if(out[4*q+3]&&!visited[q]){visited[q]=1;indices[size++]=q}
    }
    if(size<15)for(let i=0;i<size;i++)out.writeUInt32LE(0,indices[i]*4)
  }
  return sha(out)
}

function movieGraph(movie,job,graph) {
  const p=movie.indexOf('{"92": {')
  assert.ok(p>=16&&movie.toString('ascii',p-12,p-8)==='data','missing ComfyUI prompt')
  const embedded=json(movie.subarray(p,p+movie.readUInt32BE(p-16)-16))
  const stsz=movie.indexOf('stsz'),stts=movie.indexOf('stts'),mdhd=movie.indexOf('mdhd')
  assert.ok([stsz,stts,mdhd].every(i=>i>0&&i<p))
  const fps=movie.readUInt32BE(mdhd+16)/movie.readUInt32BE(stts+16)
  equal([movie.readUInt32BE(stsz+12),movie.readUInt32BE(stts+12),fps],[job.frames,job.frames,24],'ProRes timing '+job.clip)
  const legacy=job.movie.startsWith('yu-draw16/')
  assert.equal(embedded['105:104'].class_type,'MiniMaxH3ImageToVideo')
  assert.equal(embedded['105:14'].class_type,'SamplerCustomAdvanced')
  equal(embedded['105:10'].inputs.samples,['105:14',0],'sampler')
  equal(embedded['105:91'].inputs.images,['105:10',0],'VAE')
  equal(embedded['92'].inputs.video,['105:91',0],'video')
  for(const node of Object.values(embedded))if(node.class_type==='LoadImage') {
    const input=job.controls.find(c=>path.basename(c.file)===node.inputs.image)
    assert.ok(input,'unarchived input '+job.clip)
    assert.equal(node.is_changed?.[0],legacy?input.template_hash:input.sha256)
    if(!legacy)delete node.is_changed
  }
  equal(embedded,graph,'MOV workflow '+job.clip)
}

function decode(file,job,exe,temp,format='rgb48be') {
  const dir=fs.mkdtempSync(path.join(temp||os.tmpdir(),'yu-verify-'))
  const output=path.join(dir,'frames.rgb')
  try {
    execFileSync(exe,['-nostdin','-hide_banner','-loglevel','error','-threads','4','-i',file,
      '-map','0:v:0','-fps_mode','passthrough','-pix_fmt',format,'-f','rawvideo','-n',output],
      {stdio:'inherit',windowsHide:true})
    const bytes=read(output)
    assert.equal(bytes.length,job.width*job.height*(format==='rgb24'?3:6)*job.frames,'decoded size '+job.clip)
    return bytes
  } finally {
    if(fs.existsSync(output))fs.unlinkSync(output)
    fs.rmdirSync(dir)
  }
}

function verifyAtlas(project,index,origins,paired) {
  const manifest=json(read(below(project,res+'manifest.json')))
  const all=[...manifest.clips,...manifest.entry_variants]
  equal(all.map(c=>[c.key,c.atlas_cells]),index.exposures,'exposure selection changed')
  assert.equal(new Set(all.flatMap(c=>c.atlas_cells)).size,origins.size)
  assert.equal(manifest.cells.length,origins.size)
  const scratch=Buffer.alloc(640*640*4)
  let verified=0
  for(const page of manifest.atlases) {
    assert.equal(page.first_cell,verified)
    assert.ok(page.file.startsWith(tex))
    const sheet=png(read(below(project,page.file)))
    for(let i=0;i<page.count;i++) {
      const cell=manifest.cells[verified], record=origins.get(verified)
      assert.equal(cell.index,verified++)
      for(const [k,v] of Object.entries(record))equal(cell[k],v,'origin mismatch '+cell.pose+' / '+k)
      const [x,y,w,h]=cell.region,[left,top,cw,ch]=cell.bounds
      assert.ok(w===cw&&h===ch&&x>=0&&y>=0&&left>=0&&top>=0&&w>0&&h>0&&
        x+w<=sheet.w&&y+h<=sheet.h&&left*2+w===640&&top+h<=640,'atlas bounds '+cell.pose)
      scratch.fill(0)
      for(let j=0;j<h;j++) {
        const a=((y+j)*sheet.w+x)*4
        sheet.pixels.copy(scratch,((top+j)*640+left)*4,a,a+4*w)
      }
      assert.equal(sha(scratch),record.rgba_sha256,'atlas hash '+cell.pose)
      if(paired.has(cell.clip)){
        const {pixels,width,height}=paired.get(cell.clip)
        const [step,ox,oy]=cell.sample_rgb24
        const size=width*height*3
        const raw=pixels.subarray(cell.source_frame*size,(cell.source_frame+1)*size)
        assert.equal(sha(raw),cell.raw_sha256,'input frame '+cell.pose)
        for(let y=top;y<top+h;y++)for(let x=left;x<left+w;x++){
          const pos=(y*640+x)*4
          if(!scratch[pos+3])continue
          const u=Math.floor(x*step+ox),v=Math.floor(y*step+oy)
          const p=(v*width+u)*3
          assert.ok(u>=0&&u<width&&v>=0&&v<height&&scratch[pos+3]===255 &&
            scratch[pos]===raw[p] && scratch[pos+1]===raw[p+1] && scratch[pos+2]===raw[p+2],
            'whole-frame sample '+cell.pose)
        }
      }
    }
  }
  assert.equal(verified,origins.size)
  return verified
}

function audit(root,options={}) {
  const index=json(read(below(root,'generation/index.json')))
  const origins=new Map(), jobs=new Set(),selected=new Set()
  const stats={image_files:0,image_cells:0,jobs:0,controls:0,video_cells:0,raw_png_files:0,movies:0,
    selected_rgb48_frames:0,video_cells_resampled:0,atlas_cells:0}
  function remember(f,record) {
    const {cell, ...fields}=f
    assert.ok(Number.isInteger(cell)&&cell>=0&&!origins.has(cell))
    origins.set(cell,{...record,...fields})
  }
  for(const [src,img] of Object.entries(index.imagegen)) {
    const image=png(checked(below(root,img.file),img.sha256))
    const q=json(checked(below(root,img.prompt),img.prompt_sha256))
    assert.equal(q.id,src)
    assert.ok(q.prompt.trim())
    equal(q.referenced_image_paths.length,img.references.length,'reference count '+src)
    for(const ref of img.references)checked(below(root,ref.file),ref.sha256)
    for(const f of img.selections) {
      assert.equal(sampleImage(image,f),f.rgba_sha256,'ImageGen sample '+f.pose)
      remember(f,{source:'ImageGen',src,source_file:'res://'+tex+'sources/'+img.file,
        raw_sha256:img.sha256,prompt_sha256:img.prompt_sha256})
      stats.image_cells++
    }
    stats.image_files++
  }
  for(const [clip,job] of Object.entries(index.comfyui)) {
    const {prompt_id,crop,workflow_sha256,phase_sha256,movie_sha256}=job
    assert.ok(clip===job.clip&&!jobs.has(prompt_id)&&/^[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}$/i.test(prompt_id))
    jobs.add(prompt_id)
    const flow=json(checked(below(root,job.workflow),workflow_sha256))
    const phase=json(checked(below(root,job.phase),phase_sha256))
    const params=flow['105:104'].inputs
    equal([params.width,params.height,params.length,flow['105:15'].inputs.noise_seed],
      [job.width,job.height,job.requested_frames,phase.seed],'workflow parameters '+clip)
    equal(phase.crop,crop,'crop '+clip)
    equal(phase.files,job.controls.map(c=>path.basename(c.file)),'guides '+clip)
    for(const c of job.controls){checked(below(root,c.file),c.sha256);stats.controls++}
    let rgb
    if(options.movies) {
      const file=below(options.movies,job.movie)
      movieGraph(checked(file,movie_sha256),job,flow)
      if(options.ffmpeg)rgb=decode(file,job,options.ffmpeg,options.temp)
      stats.movies++
    }
    const frameSize=job.width*job.height*6
    for(const f of job.selections) {
      const n=f.source_frame
      assert.ok(Number.isInteger(n)&&n>=0&&n<job.frames)
      const {rgb48be_sha256,...rest}=f
      let native
      if(options.raw) {
        const raw=checked(below(options.raw,clip+'/raw/'+String(n).padStart(3,'0')+'.png'),f.raw_sha256)
        native=png(raw,false).pixels
        assert.equal(sha(native),rgb48be_sha256,'original PNG '+f.pose)
        stats.raw_png_files++
      }
      if(rgb) {
        native=rgb.subarray(n*frameSize,(n+1)*frameSize)
        assert.equal(sha(native),rgb48be_sha256,'movie decode '+f.pose)
        selected.add(clip+'#'+n)
      }
      if(native) {
        assert.equal(sampleMovie(native,crop,f),f.rgba_sha256,'video sample '+f.pose)
        stats.video_cells_resampled++
      }
      remember(rest,{source:'ComfyUI',clip,prompt_id,crop,workflow_sha256,phase_sha256,movie_sha256})
      stats.video_cells++
    }
    stats.jobs++
  }
  const paired=new Map()
  stats.paired_cells=0
  for(const [clip,job] of Object.entries(index.paired||{})){
    const {prompt_id,model,workflow_sha256,movie_sha256,width,height}=job
    assert.ok(clip===job.clip&&!jobs.has(prompt_id)&&/^[a-f\d-]{36}$/i.test(prompt_id))
    jobs.add(prompt_id)
    const flow=json(checked(below(root,job.workflow),workflow_sha256))
    const movie=below(root,job.movie)
    checked(movie,movie_sha256)
    const seedance=model==='Seedance 2.6'
    const node=flow[seedance?'38':'105:104']
    assert.equal(node.class_type,seedance?'ByteDance2FirstLastFrameNode':'MiniMaxH3ImageToVideo')
    const p=node.inputs
    if(seedance)equal([p.model,p.seed,p['model.duration'],p['model.resolution']],[model,job.seed,4,'720p'])
    else equal([p.width,p.height,p.length,flow['105:15'].inputs.noise_seed],[width,height,job.frames,job.seed])
    assert.equal(job.controls.length,2)
    for(const [i,id] of [p.first_frame,p.last_frame].entries()){
      const input=flow[id[0]],c=job.controls[i]
      assert.equal(input.class_type,'LoadImage')
      assert.equal(input.inputs.image,path.basename(c.file))
      checked(below(root,c.file),c.sha256)
      stats.controls++
    }
    if(options.pairedFfmpeg){
      paired.set(clip,{width,height,pixels:decode(movie,job,options.pairedFfmpeg,options.temp,'rgb24')})
    }
    for(const f of job.selections){
      assert.ok(Number.isInteger(f.source_frame)&&f.source_frame>=0&&f.source_frame<job.frames)
      assert.ok(f.sample_rgb24.length===3&&f.sample_rgb24.every(Number.isFinite))
      remember(f,{source:'ComfyUI',model,clip,prompt_id,workflow_sha256,movie_sha256})
      stats.paired_cells++
      stats.video_cells++
    }
    stats.jobs++
  }
  if(options.project)stats.atlas_cells=verifyAtlas(options.project,index,origins,paired)
  if(paired.size&&options.project)stats.paired_verified=stats.paired_cells
  stats.selected_rgb48_frames=selected.size
  return stats
}

if(require.main===module) {
  const args=process.argv.slice(2)
  const options={project:path.resolve(__dirname,'../../../../../../..')}
  while(args.length) {
    const flag=args.shift()
    if(flag==='--sources-only'){delete options.project;continue}
    if(flag==='--paired-ffmpeg'){
      assert.ok(args.length,'expected ffmpeg path')
      options.pairedFfmpeg=args.shift()
      continue
    }
    assert.ok(['--project','--movies','--ffmpeg','--raw','--temp'].includes(flag)&&args.length,'unknown or missing argument '+flag)
    options[flag.slice(2)]=args.shift()
  }
  assert.ok(!options.ffmpeg||options.movies,'--ffmpeg also needs --movies')
  console.log(JSON.stringify(audit(path.resolve(__dirname,'..'),options),null,2))
}
module.exports={png,audit,sha,json,movieGraph}
