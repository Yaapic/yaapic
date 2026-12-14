-- HMAC request signing and a tiny CSV importer and exporter (plugin API 1).

local HEADER = "name,method,url"

-- Auth method: adds X-Date and Authorization: HMAC <keyId>:<base64 hmac of "METHOD\nURL\nX-Date">.
function signHmac(input)
  local fields, request = input.fields, input.request
  if (fields.keyId or "") == "" or (fields.secret or "") == "" then
    return { error = "keyId and secret are required." }
  end

  local algorithm = fields.algorithm
  if algorithm == nil or algorithm == "" then
    algorithm = "sha256"
  end
  if algorithm ~= "sha256" and algorithm ~= "sha512" then
    return { error = "Unsupported algorithm " .. tostring(algorithm) .. "." }
  end

  local date = string.format("%d", math.floor(yaapic.time.now()))
  local signature = yaapic.crypto.hmacBase64(algorithm, fields.secret, request.method .. "\n" .. request.url .. "\n" .. date)
  return {
    headers = {
      { name = "X-Date", value = date },
      { name = "Authorization", value = "HMAC " .. fields.keyId .. ":" .. signature },
    },
  }
end

local function firstLine(text)
  return (text:gsub("^\239\187\191", "")):match("^[^\r\n]*")
end

-- Importer sniff: "certain" when the first line is the header.
function sniffCsv(input)
  local file = input.files[1]
  if file and firstLine(file.text) == HEADER then
    return "certain"
  end
  return "none"
end

-- Importer: one request per line; the url is everything after the second comma.
function importCsv(input)
  local items, warnings, first = {}, {}, true
  for line in (input.files[1].text:gsub("^\239\187\191", "")):gmatch("[^\r\n]+") do
    if first then
      first = false
    else
      local name, method, url = line:match("^([^,]*),([^,]*),(.*)$")
      if name then
        items[#items + 1] = { type = "request", name = name, method = method, url = url }
      else
        warnings[#warnings + 1] = "Line skipped: " .. line
      end
    end
  end

  local result = { name = (input.name:gsub("%.csv$", "")), items = items }
  if #warnings > 0 then
    result.warnings = warnings
  end
  return result
end

local function collect(items, lines, state)
  for _, item in ipairs(items) do
    if item.type == "folder" then
      state.flattened = true
      collect(item.items or {}, lines, state)
    else
      lines[#lines + 1] = (item.name:gsub(",", " ")) .. "," .. item.method .. "," .. item.url
    end
  end
end

-- Exporter: one CSV file; folders are flattened (with a warning) and commas in names become spaces.
function exportCsv(source)
  local lines, state = { HEADER }, {}
  collect(source.items or {}, lines, state)
  local result = {
    files = { { name = (source.name:gsub("[^%w%-_ ]", "_")) .. ".csv", text = table.concat(lines, "\n") .. "\n" } },
  }
  if state.flattened then
    result.warnings = { "Folders were flattened." }
  end
  return result
end
