-- Register the two image-generated views at the native footwear scale.
-- Each half of the sheet is a 32 x 32 cel, with its lowest sole at y=29.
local scriptPath = debug.getinfo(1, 'S').source:gsub('^@', ''):gsub('\\', '/')
local root = app.params.project or assert(scriptPath:match('^(.*)/scripts/tools/art/'))
local folder = root .. '/assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/high/sources/'
local source = Image{fromFile=folder .. 'downstroke-boots-imagegen.png'}
local sheet = Image(64, 32, ColorMode.RGB)
local pc = app.pixelColor
local views = {
    {left=330, top=312, right=658, bottom=712, x=4, width=19, height=28},
    {left=1025, top=318, right=1463, bottom=705, x=35, width=24, height=27},
}
for _, view in ipairs(views) do
    for y=0,view.height-1 do
        local first, last
        local row=30-view.height+y
        for x=0,view.width-1 do
            local u=math.floor(view.left+(x+.5)*(view.right-view.left)/view.width)
            local v=math.floor(view.top+(y+.5)*(view.bottom-view.top)/view.height)
            local c=source:getPixel(u,v)
            if pc.rgbaA(c)>=160 then
                sheet:putPixel(view.x+x,row,
                    pc.rgba(pc.rgbaR(c),pc.rgbaG(c),pc.rgbaB(c),255))
                first=first or view.x+x
                last=view.x+x
            end
        end
        -- The generated alpha also keyed a bright glint inside the folded lip.
        -- Restore its inner lining; the exterior and the open arch stay transparent.
        if first and y<8 then
            for x=first+1,last-1 do
                if pc.rgbaA(sheet:getPixel(x,row))==0 then
                    local lining=y<3 and pc.rgba(123,78,66,255) or pc.rgba(235,165,80,255)
                    sheet:putPixel(x,row,lining)
                end
            end
        end
    end
end
sheet:saveAs(folder .. 'downstroke-boots-native.png')
