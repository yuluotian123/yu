-- Re-export checked-in editable masters when entered from a per-animation Aseprite tool.
if not app.params.work then
    return function(project,kind)
        local path=project..'/assets/textures/sprites/amber_fox_style_v2/greatsword_stance_'..kind..'/'
        local f=assert(io.open(project..'/assets/resources/sprites/amber_fox_style_v2/greatsword_stance_'..kind..'/manifest.json','r'))
        local manifest=json.decode(f:read('*a')); f:close()
        local atlases={}
        for _,c in ipairs(manifest.clips) do
            local folder=path..(c.pair or c.key)..'/'
            local name=c.prefix or 'attack'
            local source=(kind=='transition') and path..c.editable or folder..'sources/'..name..'.aseprite'
            local s=app.open(source)
            local columns=(kind=='attack') and 6 or 8
            if kind=='attack' and c.source_clock then columns=4 end
            local total=(kind=='transition') and 32 or #s.frames
            if not atlases[folder] then atlases[folder]=Image(columns*s.width,math.ceil(total/columns)*s.height,ColorMode.RGB) end
            for i=1,#s.frames do
                local im=Image(s.width,s.height,ColorMode.RGB);im:drawSprite(s,i)
                im:saveAs(folder..'frames/'..name..string.format('_%03d.png',i-1))
                local slot=i-1+((name=='return') and 16 or 0)
                atlases[folder]:drawImage(im,Point((slot%columns)*s.width,math.floor(slot/columns)*s.height))
            end
            s:close()
        end
        for folder,atlas in pairs(atlases) do atlas:saveAs(folder..kind..'-atlas.png') end
    end
end

-- Assemble the full-body drawings, then reopen each native master for export.
local root=app.params.project..'/'
local scratch=app.params.work..'/'
local jobs=json.decode(io.open(scratch..'jobs.json','r'):read('*a'))
for _,job in ipairs(jobs) do
    local sprite=Sprite(job.width,384,ColorMode.RGB)
    local layers={}
    for i,name in ipairs(job.layers) do
        local l=(i==1) and sprite.layers[1] or sprite:newLayer()
        l.name=name
        layers[i]=l
    end
    for i,frame in ipairs(job.frames) do
        if i>1 then sprite:newEmptyFrame() end
        sprite.frames[i].duration=frame.ms/1000
        for j,cel in ipairs(frame.cels) do
            if #cel>0 then
                local im=Image{fromFile=scratch..cel[1]}
                sprite:newCel(layers[j],i,im,Point(cel[2],cel[3]))
            end
        end
    end
    for _,tag in ipairs(job.tags) do
        sprite:newTag(tag[1]+1,tag[2]+1).name=tag[3]
    end
    sprite:saveAs(root..job.master)
    sprite:close()
    local check=app.open(root..job.master)
    for i,frame in ipairs(job.frames) do
        local im=Image(check.width,check.height,ColorMode.RGB)
        im:drawSprite(check,i)
        im:saveAs(root..frame.export)
    end
    check:close()
    print(job.master, #job.frames)
end
