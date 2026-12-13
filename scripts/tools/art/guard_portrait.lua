-- One native-resolution drawing supplies the ears, hair, eyes and jaw of
-- every guard. These row limits trace the old hair against the cape and arms.
local Portrait={}
local outlines={
    high={{166,120,177},{186,120,179},{200,120,179},{207,120,177},{212,120,173},{216,130,171},{218,138,165},{220,142,153}},
    mid={{167,124,185},{190,124,185},{207,124,185},{212,133,184},{215,140,180},{218,146,176},{221,152,169}},
    low={{165,119,183},{189,119,183},{205,119,183},{211,126,183},{216,135,181},{219,143,175},{222,149,170}},
}
local pc=app.pixelColor

function Portrait.new(idle)
    local source=app.open(idle..'sources/mid.aseprite')
    local overlap=source.layers[3]:cel(1)
    local raw=Image(320,384,ColorMode.RGB)
    raw:drawImage(overlap.image,Point(overlap.position.x+32,overlap.position.y))
    source:close()
    local head=Image(320,384,ColorMode.RGB)
    local queue={{158,198}}
    local i=1
    while i<=#queue do
        local x,y=table.unpack(queue[i]);i=i+1
        if x>=126 and x<=188 and y>=166 and y<=224 then
            local color=raw:getPixel(x,y)
            if pc.rgbaA(color)>0 then
                head:putPixel(x,y,color);raw:putPixel(x,y,0)
                for oy=-1,1 do for ox=-1,1 do queue[#queue+1]={x+ox,y+oy} end end
            end
        end
    end
    local shapes={open=head}
    for _,state in ipairs({'half','blink','reopen'}) do
        local ref=Image{fromFile=idle..'sources/video-inputs/mid-'..state..'.png'}
        local alt=Image(head)
        for y=199,212 do for x=157,179 do
            local c=ref:getPixel(2*(x-32),2*(y-128))
            if head:getPixel(x,y)~=0 and pc.rgbaG(c)<pc.rgbaR(c) then alt:putPixel(x,y,c) end
        end end
        shapes[state]=alt
    end
    local swords={}
    for _,guard in ipairs({'high','mid','low'}) do
        local s=app.open(idle..'sources/'..guard..'.aseprite')
        local cel=s.layers[guard=='high' and 3 or 2]:cel(1)
        local im=Image(320,384,ColorMode.RGB)
        im:drawImage(cel.image,Point(cel.position.x+32,cel.position.y))
        swords[guard]=im;s:close()
    end
    return {heads=shapes,swords=swords}
end

function Portrait.apply(model,body,guard,n,keys)
    local p=keys[1]
    for _,key in ipairs(keys) do if key[1]<=n then p=key end end
    local dx,dy=p[2],p[3]
    local sx,sy=dx-keys[1][2],dy-keys[1][3]
    local fixed=Image(body)
    local limits=outlines[guard]
    local sword=model.swords[guard]
    local front=Image(320,384,ColorMode.RGB)
    for i=1,#limits-1 do
        local a,b=limits[i],limits[i+1]
        for y=a[1],b[1]-1 do
            local t=(y-a[1])/(b[1]-a[1])
            local left=math.floor(a[2]*(1-t)+b[2]*t)
            local right=math.ceil(a[3]*(1-t)+b[3]*t)
            for x=left,right do
                local c=body:getPixel(x+sx,y+sy)
                local behind=0
                if sword then
                    behind=sword:getPixel(x,y)
                    local blue=pc.rgbaB(c)>pc.rgbaR(c)+3 and pc.rgbaB(c)>pc.rgbaG(c)+1
                    if blue and pc.rgbaA(c)>0 then behind=c end
                    if guard=='low' and blue and y>=214 then front:putPixel(x+sx,y+sy,c) end
                end
                if guard=='high' and y<=176 and x>=163 then behind=c end
                if pc.rgbaA(behind)==0 and y>=212 and ((x-160)/12)^2+((y-221)/11)^2<1 then
                    local collar=body:getPixel(x+sx,math.max(223,y+4)+sy)
                    if pc.rgbaA(collar)>0 then behind=collar end
                end
                fixed:putPixel(x+sx,y+sy,behind)
            end
        end
    end
    local expression=(n==39 or n==40) and 'half' or ((n>=41 and n<=43) and 'blink' or ((n==44 or n==45) and 'reopen' or 'open'))
    fixed:drawImage(model.heads[expression],Point(dx,dy))
    fixed:drawImage(front)
    return fixed
end

return Portrait
