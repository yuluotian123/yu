-- Offline Aseprite posing. The upper silhouette and the sword move rigidly
-- together. The influence falls away through the knees to the planted boots.
local Pose = {}

local function smooth(value)
    value = math.max(0, math.min(1, value))
    return value * value * (3 - 2 * value)
end

function Pose.sample(keys, frame)
    for i = 2, #keys do
        local a, b = keys[i - 1], keys[i]
        if frame <= b[1] then
            local t = smooth((frame - a[1]) / (b[1] - a[1]))
            local values = {}
            for column = 2, #a do
                values[column - 1] = a[column] + (b[column] - a[column]) * t
            end
            return table.unpack(values)
        end
    end
    return table.unpack(keys[#keys], 2)
end

-- At the contact poses the blade is the only opaque shape in front of the
-- hands. Measure its actual contour so the pin follows the visible steel.
local function bladeTip(image, minX)
    local bounds = image:shrinkBounds()
    local right = bounds.x + bounds.width - 1
    local bottom = bounds.y + bounds.height - 1
    for y = bottom, bounds.y, -1 do
        for x = right, minX, -1 do
            if app.pixelColor.rgbaA(image:getPixel(x, y)) > 0 then return x, y end
        end
    end
    error("Missing blade at lower contact")
end

local function bladeAngle(image)
    local bounds = image:shrinkBounds()
    local edge = bounds.x + bounds.width - 1
    local function centerY(x)
        local total, count = 0, 0
        for y = bounds.y, bounds.y + bounds.height - 1 do
            if app.pixelColor.rgbaA(image:getPixel(x, y)) > 0 then
                total, count = total + y, count + 1
            end
        end
        return total / math.max(1, count)
    end
    -- Sample the interior of the projecting blade, away from its shaped tip.
    return math.deg(math.atan(centerY(edge - 15) - centerY(edge - 51), 36))
end

function Pose.resolve(image, track, frame)
    local dx, dy, angle, pin, level = Pose.sample(track.keys, frame)
    if level and level > 0 then
        local slope = math.min(12, math.max(-12, bladeAngle(image)))
        angle = angle - slope * level
    end
    if pin and pin > 0 then
        local tipX, tipY = bladeTip(image, track.pivot[1] + 70)
        local rad = math.rad(angle)
        local x, y = tipX - track.pivot[1], tipY - track.pivot[2]
        local rotatedX = track.pivot[1] + x * math.cos(rad) - y * math.sin(rad)
        local rotatedY = track.pivot[2] + x * math.sin(rad) + y * math.cos(rad)
        dx = dx + pin * (track.contact[1] - rotatedX - dx)
        dy = dy + pin * (track.contact[2] - rotatedY - dy)
    end
    return {dx, dy, angle}
end

function Pose.draw(source, pivot, ankle, motion)
    local dx, dy, angle = table.unpack(motion)
    if math.abs(dx) + math.abs(dy) + math.abs(angle) < 0.00001 then return source end
    local cx, cy = pivot[1], pivot[2]
    local cos, sin = math.cos(math.rad(angle)), math.sin(math.rad(angle))
    local output = Image(source.width, source.height, ColorMode.RGB)
    local bounds = source:shrinkBounds()
    local radius = math.sqrt(source.width ^ 2 + source.height ^ 2)
    local pad = math.ceil(math.abs(dx) + math.abs(dy) + radius * math.abs(math.rad(angle))) + 2
    for x = math.max(0, bounds.x - pad), math.min(source.width - 1, bounds.x + bounds.width + pad) do
        -- The sloped edge carries the rigid blade past the knee on low poses.
        local top = cy + 6 + math.max(0, x - cx - 9) * 0.82
        local bottom = math.max(ankle, top + 14)
        for y = math.max(0, bounds.y - pad), math.min(source.height - 1, bounds.y + bounds.height + pad) do
            local weight = smooth((bottom - y) / (bottom - top))
            local tx, ty = x - dx - cx, y - dy - cy
            local sx = math.floor(x + weight * (cx + cos * tx + sin * ty - x) + 0.5)
            local sy = math.floor(y + weight * (cy - sin * tx + cos * ty - y) + 0.5)
            if sx >= 0 and sx < source.width and sy >= 0 and sy < source.height then
                output:putPixel(x, y, source:getPixel(sx, sy))
            end
        end
    end
    return output
end

return Pose
