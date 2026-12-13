-- The Python packer runs the keys pass, prepares registered in-betweens, then
-- runs this drawing pass. The game uses only the exported SpriteFrames.
local file = debug.getinfo(1,'S').source:gsub('^@',''):gsub('\\','/')
local root = app.params.project or assert(file:match('^(.*)/scripts/tools/art/[^/]+$'))
local current=assert(io.open(root..'/assets/resources/sprites/amber_fox_style_v2/greatsword_stance_transition/manifest.json','r'))
local builder=json.decode(current:read('*a')).builder;current:close()
if builder=='scripts/tools/art/build_sword_forms.py' then
    dofile(root..'/scripts/tools/art/sword_forms_aseprite.lua')(root,'transition');return
end
local group = 'amber_fox_style_v2/greatsword_stance_transition/'
local tex = root..'/assets/textures/sprites/'..group
local meta = root..'/assets/resources/sprites/'..group
local idle = root..'/assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/'
local work = root..'/.godot/art-validation/stance_switch_authoring/'
local width,height,count,fps = 320,384,16,60
local function frameMs(i) return math.floor(i*1000/fps+.5)-math.floor((i-1)*1000/fps+.5) end
local pairsOfGuards = {{'high','mid'},{'mid','low'},{'high','low'}}

local function composite(sprite,n)
    local image=Image(sprite.width,sprite.height,ColorMode.RGB)
    image:drawSprite(sprite,n)
    return image
end

local function layerImage(layer,n,offsetX)
    local cel=assert(layer:cel(n))
    local image=Image(width,height,ColorMode.RGB)
    image:drawImage(cel.image,Point(cel.position.x+(offsetX or 0),cel.position.y))
    return image
end

if app.params.stage=='keys' then
    local keys=work..'keys/'
    app.fs.makeAllDirectories(keys)
    for _,ends in ipairs(pairsOfGuards) do
        local pair=table.concat(ends,'-')
        local sprite=app.open(tex..pair..'/sources/transition.aseprite')
        for n=1,#sprite.frames do composite(sprite,n):saveAs(keys..pair..'-'..(n-1)..'.png') end
        sprite:close()
    end
    for _,guard in ipairs({'high','mid','low'}) do
        local breathing=app.open(idle..guard..'/sources/idle.aseprite')
        local first=composite(breathing,1)
        assert(first:isEqual(Image{fromFile=idle..guard..'/frames/idle_000.png'}))
        first:saveAs(keys..guard..'.png')
        for i,layer in ipairs(breathing.layers) do layerImage(layer,1):saveAs(keys..guard..'-idle-'..i..'.png') end
        for phase=1,2 do
            local frame=1+#breathing.frames*phase//3
            composite(breathing,frame):saveAs(keys..guard..'-breath-'..phase..'.png')
            layerImage(breathing.layers[1],frame):saveAs(keys..guard..'-tail-'..phase..'.png')
        end
        breathing:close()

        local source=app.open(idle..'sources/'..guard..'.aseprite')
        local weapon=guard=='high' and 3 or 2
        local offset=(width-source.width)//2
        layerImage(source.layers[weapon],1,offset):saveAs(keys..guard..'-weapon.png')
        layerImage(source.layers[weapon+1],1,offset):saveAs(keys..guard..'-overlap.png')
        if guard=='mid' then layerImage(source.layers[weapon+1],1,offset):saveAs(keys..'head.png') end
        source:close()
    end
    print('Exported original guard cels and native-resolution pose keys.')
    return
end

local function write(path,data)
    local stream=assert(io.open(path,'wb'))
    stream:write(data)
    stream:close()
end

local function plain(value)
    if type(value)~='userdata' and type(value)~='table' then return value end
    local result={}
    for k,v in pairs(value) do result[k]=plain(v) end
    for k,v in ipairs(value) do result[k]=plain(v) end
    return result
end

local function addCel(sprite,layer,n,image)
    if image:isEmpty() then return end
    local existing=layer:cel(n)
    if existing then existing.image=image else sprite:newCel(layer,n,image,Point(0,0)) end
end

local input=assert(io.open(work..'drawings.json','rb'),'Run package_stance_transitions.py --build to prepare the drawings.')
local drawings=plain(json.decode(input:read('*a')))
input:close()
local lines={'[gd_resource type="SpriteFrames" format=3]',''}
local regions,animations,previews={},{},{}
local entries={}
local manifest={schema=3,revision=4,date='2026-11-22',fps=fps,canvas={width,height},foot_anchor={160,347},
    parry_frames={5,12},preview='greatsword-stance-transitions-v4.gif',
    runtime_comparison='greatsword-stance-switch-comparison-v4.gif',entry_idle_phases={0,24,48},
    authoring='Registered whole-character keys from one take per pair. Original layered idle artwork supplies the portrait, feet, tail, hilt, steel and hand occlusions.',
    motion_source='scripts/tools/art/stance_switch_motion.py',clips={}}

for pairIndex,ends in ipairs(pairsOfGuards) do
    local pair=table.concat(ends,'-')
    local dir=tex..pair..'/'
    local atlas=Image(width*8,height*4,ColorMode.RGB)
    lines[#lines+1]=string.format('[ext_resource type="Texture2D" path="res://assets/textures/sprites/%s%s/transition-atlas.png" id="atlas%d"]',group,pair,pairIndex)
    for way=1,2 do
        local from,to=ends[way],ends[3-way]
        local direction=from..'-'..to
        local prefix=way==1 and 'transition' or 'return'
        local name='stance_'..from..'_to_'..to
        local editable=pair..'/sources/'..from..'-to-'..to..'.aseprite'
        local sprite=Sprite(width,height,ColorMode.RGB)
        local body=sprite.layers[1]
        body.name='身体、承重与尾巴'
        local portrait=sprite:newLayer();portrait.name='统一头部原画 · 整像素平移'
        local blade=sprite:newLayer();blade.name='同一大剑与遮挡'
        local gloves=sprite:newLayer();gloves.name='双手握柄'
        local alternatives={}
        for phase=1,2 do
            local layer=sprite:newLayer()
            layer.name='呼吸衔接 '..phase
            layer.isVisible=false
            alternatives[phase]=layer
        end
        local frames,refs={},{}
        for i=1,count do
            if i>1 then sprite:newEmptyFrame(i) end
            local function cel(part)
                return Image{fromFile=work..direction..'/'..part..string.format('-%02d.png',i-1)}
            end
            addCel(sprite,body,i,cel('body'))
            addCel(sprite,portrait,i,cel('portrait'))
            addCel(sprite,blade,i,cel('blade'))
            addCel(sprite,gloves,i,cel('hands'))
            if i==2 or i==3 then
                for phase,layer in ipairs(alternatives) do addCel(sprite,layer,i,cel('entry-'..phase)) end
            end
            sprite.frames[i].duration=frameMs(i)/1000
            frames[i]=composite(sprite,i)
        end
        sprite:newTag(1,count).name=name
        sprite:saveAs(tex..editable)
        sprite:close()
        local reopened=app.open(tex..editable)
        local entryRecords={}
        for phase=1,2 do
            local altName=name..'_breath_'..phase
            local entry={name=altName,frames={}}
            entryRecords[phase]={}
            for i=2,3 do
                local im=layerImage(reopened.layers[4+phase],i)
                assert(im:isEqual(Image{fromFile=work..direction..string.format('/entry-%d-%02d.png',phase,i-1)}))
                entry.frames[#entry.frames+1]={image=im,registration=entryRecords[phase]}
            end
            entries[#entries+1]=entry
        end
        for i=1,count do
            local image=composite(reopened,i)
            assert(image:isEqual(frames[i]) and math.floor(reopened.frames[i].duration*1000+.5)==frameMs(i))
            local offset=drawings[direction].records[i].head_offset
            local registered=layerImage(reopened.layers[2],i)
            local atOrigin=Image(width,height,ColorMode.RGB)
            atOrigin:drawImage(registered,Point(-offset[1],-offset[2]))
            local master=Image{fromFile=work..'keys/portrait-master.png'}
            assert(atOrigin:isEqual(master),name..' portrait changed at '..i)
            manifest.portrait_frames_verified=(manifest.portrait_frames_verified or 0)+1
            if i==1 or i==count then
                local guard=i==1 and from or to
                assert(image:isEqual(Image{fromFile=idle..guard..'/frames/idle_000.png'}),name..' endpoint '..i)
            end
            local bounds=image:shrinkBounds()
            assert(bounds.x>0 and bounds.y>0 and bounds.x+bounds.width<width and bounds.y+bounds.height<height,name..' clipped')
            image:saveAs(dir..'frames/'..prefix..string.format('_%03d.png',i-1))
            local slot=(way-1)*count+i-1
            local x,y=slot%8*width,slot//8*height
            atlas:drawImage(image,Point(x,y))
            local id=name..'_'..(i-1)
            regions[#regions+1]=string.format('[sub_resource type="AtlasTexture" id="%s"]\natlas = ExtResource("atlas%d")\nregion = Rect2(%d, %d, %d, %d)\nfilter_clip = true\n',id,pairIndex,x,y,width,height)
            refs[i]='{"duration": 1, "texture": SubResource("'..id..'")}'
        end
        reopened:close()
        previews[#previews+1]=frames
        animations[#animations+1]=string.format('{"frames": [%s], "loop": 0, "name": &"%s", "speed": %d}',table.concat(refs,', '),name,fps)
        manifest.clips[#manifest.clips+1]={name=name,from=from,to=to,pair=pair,prefix=prefix,editable=editable,
            source=pair..'/sources/transition.aseprite',frames=count,duration=count/fps,
            keys=drawings[direction].keys,records=drawings[direction].records,entry_regions=entryRecords}
    end
    atlas:saveAs(dir..'transition-atlas.png')
end
lines[#lines+1]=''
lines[#lines+1]=table.concat(regions,'\n')
lines[#lines+1]='[resource]\nanimations = ['..table.concat(animations,',\n')..']\n'
write(meta..'sprite_frames.tres',table.concat(lines,'\n'))

-- The two optional entry drawings per breathing sample keep the full game
-- canvas via AtlasTexture margins. Only the nontransparent pixels are stored.
local atlasWidth=768
local x,y,rowHeight=1,1,0
local entryRegions,entryAnimations={},{}
for _,entry in ipairs(entries) do
    local refs={}
    for i,frame in ipairs(entry.frames) do
        local b=frame.image:shrinkBounds()
        if x+b.width+1>atlasWidth then x,y,rowHeight=1,y+rowHeight+2,0 end
        frame.bounds=b
        frame.x,frame.y=x,y
        table.insert(frame.registration,{x,y,b.width,b.height,b.x,b.y})
        local id=entry.name..'_'..i
        entryRegions[#entryRegions+1]=string.format('[sub_resource type="AtlasTexture" id="%s"]\natlas = ExtResource("atlas")\nregion = Rect2(%d, %d, %d, %d)\nmargin = Rect2(%d, %d, %d, %d)\nfilter_clip = true\n',id,x,y,b.width,b.height,b.x,b.y,width-b.width,height-b.height)
        refs[i]='{"duration": 1, "texture": SubResource("'..id..'")}'
        x=x+b.width+2
        rowHeight=math.max(rowHeight,b.height)
    end
    entryAnimations[#entryAnimations+1]=string.format('{"frames": [%s], "loop": 0, "name": &"%s", "speed": %d}',table.concat(refs,', '),entry.name,fps)
end
local entryAtlas=Image(atlasWidth,y+rowHeight+1,ColorMode.RGB)
for _,entry in ipairs(entries) do
    for _,frame in ipairs(entry.frames) do
        entryAtlas:drawImage(Image(frame.image,frame.bounds),Point(frame.x,frame.y))
    end
end
entryAtlas:saveAs(tex..'breath-entries.png')
write(meta..'breath_entries.tres','[gd_resource type="SpriteFrames" format=3]\n\n[ext_resource type="Texture2D" path="res://assets/textures/sprites/'..group..'breath-entries.png" id="atlas"]\n\n'..table.concat(entryRegions,'\n')..'\n[resource]\nanimations = ['..table.concat(entryAnimations,',\n')..']\n')
write(meta..'manifest.json',json.encode(manifest)..'\n')

local sheet=Sprite(width*3,height,ColorMode.RGB)
for n=0,63 do
    if n>0 then sheet:newEmptyFrame(n+1) end
    local im=Image(width*3,height,ColorMode.RGB)
    im:clear(app.pixelColor.rgba(28,31,39,255))
    local i=math.max(1,math.min(count,n%32-6))
    for pairIndex=1,3 do
        local edge=2*pairIndex-(n<32 and 1 or 0)
        im:drawImage(previews[edge][i],Point((pairIndex-1)*width,0))
    end
    addCel(sheet,sheet.layers[1],n+1,im)
    sheet.frames[n+1].duration=(math.floor((n+1)*100/fps+.5)-math.floor(n*100/fps+.5))/100
end
sheet:saveAs(root..'/docs/characters/media/protagonist/'..manifest.preview)
sheet:close()
print('Verified six editable stance changes, all 96 drawings and both idle boundaries.')
