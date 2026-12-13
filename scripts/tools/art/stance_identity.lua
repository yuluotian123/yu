-- Draw all stances from the same facial, costume and planted-boot references.
-- The pose bank still provides the acting, hands, blade and overlapping hair.
local Identity = {}
local pc = app.pixelColor
local function round(x) return math.floor(x + 0.5) end
local function smooth(x)
    x = math.max(0, math.min(1, x))
    return x * x * (3 - 2*x)
end
local function color(im, x, y)
    if x < 0 or y < 0 or x >= im.width or y >= im.height then return 0 end
    return im:getPixel(x,y)
end
local function mix(base, paint, amount)
    if amount <= 0 then return base end
    return pc.rgba(round(pc.rgbaR(base)*(1-amount)+pc.rgbaR(paint)*amount),
                   round(pc.rgbaG(base)*(1-amount)+pc.rgbaG(paint)*amount),
                   round(pc.rgbaB(base)*(1-amount)+pc.rgbaB(paint)*amount), pc.rgbaA(base))
end
local soles = {high={{114,347},{205,345}},mid={{113.5,346},{205.5,343}},low={{111,335},{207.5,346}}}
local function bootPiece(source, fx, fy)
    local mask,counts = {},{}
    local queue,selected = {},{}
    for y=fy-39,fy do for x=math.ceil(fx-42),math.floor(fx+42) do
        local c=color(source,x,y)
        if pc.rgbaA(c)>0 and not (pc.rgbaR(c)>217 and pc.rgbaG(c)>194 and pc.rgbaB(c)>150) then
            mask[y*source.width+x]=true
        end
    end end
    for seed in pairs(mask) do
        if not selected[seed] then
            queue={seed};selected[seed]=seed;counts[seed]=0
            local i=1
            while i<=#queue do
                local p=queue[i];i=i+1
                local x,y=p%source.width,math.floor(p/source.width)
                if math.abs(x-fx)<=7 and y>=fy-3 then counts[seed]=counts[seed]+1 end
                for dy=-1,1 do for dx=-1,1 do
                    local q=p+dy*source.width+dx
                    if mask[q] and not selected[q] then selected[q]=seed;queue[#queue+1]=q end
                end end
            end
        end
    end
    local best=-1;local component
    for seed,count in pairs(counts) do if count>best then component,best=seed,count end end
    assert(best>0,'Boot sole missing from approved idle')
    local out=Image(source.width,source.height,ColorMode.RGB)
    for p,seed in pairs(selected) do if seed==component then
        local x,y=p%source.width,math.floor(p/source.width)
        out:putPixel(x,y,source:getPixel(x,y))
    end end
    return out
end
local function calfX(source, foot, sole)
    local first=math.floor(foot)-42
    local start,best,center=nil,-math.huge,foot
    for x=first,math.floor(foot)+43 do
        local c=color(source,x,math.floor(sole)-36)
        local r=pc.rgbaR(c)
        local valid=x<math.floor(foot)+43 and pc.rgbaA(c)>0 and r<181 and r>pc.rgbaG(c)+12 and r>pc.rgbaB(c)+15
        if valid and not start then start=x end
        if not valid and start then
            local mid=(start+x-1)*.5
            local score=x-start-.14*math.abs(mid-foot)
            if score>best then center,best=mid,score end
            start=nil
        end
    end
    return center
end
function Identity.open(root, guidePath)
    local folder=root..'/assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/'
    local model={art={},boots={},calf={}}
    local file=assert(io.open(root..'/'..guidePath,'rb'))
    model.guides=json.decode(file:read('*a')).clips;file:close()
    for key,feet in pairs(soles) do
        local source=Image{fromFile=folder..key..'/frames/idle_000.png'}
        model.art[key]=source;model.boots[key]={};model.calf[key]={}
        for i,f in ipairs(feet)do
            model.boots[key][i]=bootPiece(source,f[1],f[2])
            model.calf[key][i]=calfX(source,f[1],f[2])-f[1]
        end
    end
    model.focus=Image{fromFile=folder..'mid/frames/idle_045.png'}
    return model
end
local neighbours={{0,-1},{0,1},{-1,0},{1,0},{-1,-1},{-1,1},{1,-1},{1,1}}
local function despill(source,sx,sy)
    local r,g,b,n=0,0,0,0
    for _,p in ipairs(neighbours) do
        local c=color(source,sx+p[1],sy+p[2])
        local cr,cg,cb=pc.rgbaR(c),pc.rgbaG(c),pc.rgbaB(c)
        if pc.rgbaA(c)>0 and cr>cg+10 and cg>=cb-3 then r,g,b,n=r+cr,g+cg,b+cb,n+1 end
    end
    if n==0 then return 0 end
    return pc.rgba(round(r/n),round(g/n),round(b/n),255)
end
local function golden(c)
    local r,g,b=pc.rgbaR(c),pc.rgbaG(c),pc.rgbaB(c)
    return pc.rgbaA(c)>0 and r>202 and r-g>23 and r-g<99 and g-b>49
end
function Identity.draw(model,name,n,source,guard)
    local rows=model.guides[name]
    local base=Image(source.width,source.height,ColorMode.RGB)
    local details=Image(source.width,source.height,ColorMode.RGB)
    if n==0 or n==#rows-1 then return source,source,details end
    local v=rows[n+1]
    local hx,hy,tx,ty,angle,scale=v[1],v[2],v[3],v[4],v[5],v[6]
    local lx,ly,rx,ry,lt,lb,rt,rb=v[7],v[8],v[9],v[10],v[11],v[12],v[13],v[14]
    local detail,ground,ax,ay,bx,by,bagX,bagY,bagWidth=v[15],v[16],v[17],v[18],v[19],v[20],v[21],v[22],v[23]
    local wx,wy,twx,twy,wrist=v[24],v[25],v[26],v[27],v[28]
    local al=calfX(source,lx,ly)-lx-model.calf[guard][1]
    local ar=calfX(source,rx,ry)-rx-model.calf[guard][2]
    local len=math.max(1,math.sqrt((bx-ax)^2+(by-ay)^2))
    local ux,uy=(bx-ax)/len,(by-ay)/len
    local co,si=math.cos(math.rad(angle)),math.sin(math.rad(angle))
    local focused=name:sub(1,7)=='attack_' and n>=13 and n<=27
    local portrait=focused and model.focus or model.art.mid
    local cream=pc.rgba(250,216,167,255)
    local bounds=source:shrinkBounds()
    local x0,x1=math.max(0,bounds.x-55),math.min(source.width-1,bounds.x+bounds.width+54)
    local y0,y1=math.max(0,bounds.y-55),math.min(source.height-1,bounds.y+bounds.height+54)
    local geometry=Image(source.width,source.height,ColorMode.RGB)
    local out=Image(source.width,source.height,ColorMode.RGB)
    local function sample(x,y)
        local side=smooth((x-lt-7)/math.max(32,rt-lt-14))
        local footX=(lx-lt+al*smooth((y-lb+82)/46))*(1-side)+(rx-rt+ar*smooth((y-rb+82)/46))*side
        local footY=(ly-lb)*(1-side)+(ry-rb)*side
        local lower=smooth((y-ty-52)/math.max(16,lb*(1-side)+rb*side-16-ty-52))
        local t=math.max(-15,math.min(len+15,(x-ax)*ux+(y-ay)*uy))
        local dist=math.sqrt((x-ax-t*ux)^2+(y-ay-t*uy)^2)
        local blade=1-smooth((dist-12)/14)
        local leg=lower*(1-blade)
        local core=(1-smooth((((x-tx)/42)^2+((y-ty)/39)^2-.45)/.95))*detail
        local size=(scale-1)*.52*core
        local waist=smooth((y-ty-14)/math.max(22,twy-ty-14))*(1-blade)+wrist*blade
        local upperX=(hx-tx)*(1-waist)+(wx-twx)*waist
        local upperY=(hy-ty)*(1-waist)+(wy-twy)*waist
        local sx=round(x+upperX*(1-leg)*(1-ground*blade)+footX*leg+(x-tx)*size)
        local sy=round(y+upperY*(1-leg)*(1-ground*blade)+footY*leg+(y-ty)*size)
        return color(source,sx,sy),sx,sy,blade
    end
    for y=y0,y1 do for x=x0,x1 do
        local c=sample(x,y)
        if pc.rgbaA(c)>0 then geometry:putPixel(x,y,c) end
    end end
    for y=y0,y1 do for x=x0,x1 do
        local original=geometry:getPixel(x,y)
        local c=original
        local nearLeft=math.abs(x-lt)<=42 and y>=lb-34 and y<=lb+9
        local nearRight=math.abs(x-rt)<=42 and y>=rb-34 and y<=rb+9
        if pc.rgbaA(c)>0 or nearLeft or nearRight then
            local _,sx,sy,blade=sample(x,y)
            local r,g,b=pc.rgbaR(original),pc.rgbaG(original),pc.rgbaB(original)
            if pc.rgbaA(c)>0 then
                local u=co*(x-tx)+si*(y-ty);local z=-si*(x-tx)+co*(y-ty)
                local oval=((u-10.4)/12)^2+((z-9.5)/10)^2
                if oval<1.02 and r>g+9 and g>=b-2 and not(r>193 and r-g<23 and g-b<23) then
                    local face=color(portrait,round(158+u),round((focused and 193 or 197)+z))
                    if pc.rgbaA(face)>0 then c=mix(c,face,detail*(1-smooth((oval-.58)/.44))) end
                end
                if x>tx-33 and x<tx+12 and y>ty+21 and y<ty+47 and golden(original) and not golden(color(geometry,x,y+2)) then
                    c=mix(c,cream,.64*detail)
                end
                local px,py=round(178+(x-bagX)/bagWidth),round(261+y-bagY)
                local bagOval=((px-177.6)/8.6)^2+((py-260.9)/9.5)^2
                if bagOval<1.02 then
                    local paint=color(model.art.high,px,py)
                    local pr,pg=pc.rgbaR(paint),pc.rgbaG(paint)
                    if pc.rgbaA(paint)>0 and pr>pg+14 and (pr<194 or (px>=177 and px<=182 and py>=258 and py<=264)) then
                        c=mix(c,paint,detail*.91*(1-smooth((bagOval-.82)/.20))*(1-blade))
                    end
                end
                if g>r+3 and g>b+20 and (x-tx)^2+(y-ty)^2<52^2 then c=despill(source,sx,sy) end
            end
            if (nearLeft or nearRight) and blade<.5 then
                local i=nearLeft and 1 or 2
                local foot,sole=nearLeft and lt or rt,nearLeft and lb or rb
                local ref=soles[guard][i]
                local boot=color(model.boots[guard][i],round(ref[1]+x-foot),round(ref[2]+y-sole))
                if pc.rgbaA(boot)>0 or pc.rgbaA(original)==0 or r<193 or (math.abs(x-foot)<26 and g<205 and b<133) then c=boot end
            end
        end
        if pc.rgbaA(c)>0 then
            out:putPixel(x,y,c)
            if c==original then base:putPixel(x,y,c) else details:putPixel(x,y,c) end
        end
    end end
    -- A cuff remap may expose a detached matte fragment. Keep anything joined
    -- to the body above this strip or large enough to be a separate blade.
    local top=math.floor(math.min(lb,rb)-64)
    local seen={}
    for y=top,y1 do for x=x0,x1 do
        local first=y*source.width+x
        if not seen[first] and pc.rgbaA(out:getPixel(x,y))>0 then
            local queue={first};seen[first]=true;local i=1;local joined=false
            while i<=#queue do
                local p=queue[i];i=i+1
                local px,py=p%source.width,math.floor(p/source.width)
                if py==top then joined=true end
                for dy=-1,1 do for dx=-1,1 do
                    local xx,yy=px+dx,py+dy;local q=yy*source.width+xx
                    if xx>=x0 and xx<=x1 and yy>=top and yy<=y1 and not seen[q] and pc.rgbaA(out:getPixel(xx,yy))>0 then
                        seen[q]=true;queue[#queue+1]=q
                    end
                end end
            end
            if not joined and #queue<=160 then for _,p in ipairs(queue) do
                local px,py=p%source.width,math.floor(p/source.width)
                out:putPixel(px,py,0);base:putPixel(px,py,0);details:putPixel(px,py,0)
            end end
        end
    end end
    return out,base,details
end
return Identity
