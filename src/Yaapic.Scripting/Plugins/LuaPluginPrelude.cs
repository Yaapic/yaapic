namespace Yaapic.Scripting.Plugins;

/// <summary>
/// The Lua plugin prelude (ADR 0033): evaluated after <c>LuaPrelude.Core</c> and <c>LuaPmJsonPrelude</c>, which provide
/// <c>console</c>, <c>yaapic.json</c>, <c>yaapic.null</c> and <c>__hostCall</c>.
/// </summary>
internal static class LuaPluginPrelude
{
    /// <summary>Extends <c>yaapic</c> with the plugin API and defines <c>__pluginInvoke</c>.</summary>
    internal const string Source = """
        do
          local hostCall, json = __hostCall, yaapic.json
          local type, tostring, pairs, error, lower = type, tostring, pairs, error, string.lower

          local function hash(algorithm)
            return function(text) return hostCall('crypto.hash', { algorithm = algorithm, text = tostring(text) }) end
          end
          local function hmac(base64)
            return function(algorithm, key, data)
              return hostCall('crypto.hmac', { algorithm = algorithm, key = tostring(key), data = tostring(data), base64 = base64 })
            end
          end

          local function send(request)
            local r = hostCall('http.send', request)
            local byName = {}
            for k, v in pairs(r.headers) do
              byName[lower(k)] = v
            end
            local headers = {
              get = function(name) return byName[lower(tostring(name))] end,
              all = function()
                local copy = {}
                for k, v in pairs(r.headers) do
                  copy[k] = v
                end
                return copy
              end,
            }
            return { status = r.status, headers = headers, body = r.body, truncated = r.truncated }
          end

          yaapic.plugin = hostCall('plugin.info')
          yaapic.crypto = { sha256 = hash('sha256'), sha512 = hash('sha512'), hmac = hmac(false), hmacBase64 = hmac(true) }
          yaapic.base64 = {
            encode = function(text) return hostCall('base64.encode', { text = tostring(text) }) end,
            decode = function(text) return hostCall('base64.decode', { text = tostring(text) }) end,
          }
          yaapic.uuid = function() return hostCall('uuid') end
          yaapic.time = { now = function() return hostCall('time.now') end }
          yaapic.http = { send = send }

          -- Runs plugin function `name` and hands its JSON result to the host (LuaState.Run returns no value, M9-32).
          __pluginInvoke = function(name, inputJson)
            local fn = _G[name]
            if type(fn) ~= 'function' then
              error('The plugin has no function ' .. tostring(name) .. '.', 0)
            end
            local result = fn(json.decode(inputJson))
            hostCall('plugin.return', { json = json.encode(result) })
          end
        end
        """;
}
