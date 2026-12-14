/// <summary>The spike's plugin preludes and entry scripts (the real ones come with M9-41 and M9-42).</summary>
internal static class Scripts
{
    /// <summary>JavaScript prelude: yaapic.crypto.sha256 and yaapic.http.send through __host, console.log, the call helper.</summary>
    internal const string PluginJsPrelude = """
        'use strict';
        (function () {
          const host = globalThis.__host;
          const fmt = (a) => (typeof a === 'string' ? a : JSON.stringify(a));
          const console = {};
          for (const level of ['log', 'info', 'warn', 'error', 'debug']) {
            console[level] = (...parts) => { host('console.plain', level + '\n' + parts.map(fmt).join(' ')); };
          }
          globalThis.console = console;
          globalThis.yaapic = Object.freeze({
            crypto: Object.freeze({ sha256: (text) => host('sha256', String(text)) }),
            http: Object.freeze({ send: (req) => { host('sleep', JSON.stringify(req)); return { status: 200 }; } }),
          });
          globalThis.__call = function (name, req) {
            const fn = globalThis[name];
            if (typeof fn !== 'function') throw new Error('The plugin does not define the function "' + name + '"');
            return fn(req);
          };
          delete globalThis.__host;
        })();
        """;

    /// <summary>JavaScript entry script core: the functions the checks call.</summary>
    internal const string JsCore = """
        function generate(req) { return req.method + ' ' + req.url + ' ' + yaapic.crypto.sha256(req.url).slice(0, 8); }
        function blocking(req) { yaapic.http.send({ url: req.url }); return generate(req); }
        async function asyncGenerate(req) { await Promise.resolve(); return generate(req); }
        function spin(req) { while (true) { } }
        function alloc(req) { const a = []; for (let i = 0; i < 200; i++) { a.push(new Array(1024 * 1024).fill(i)); } return 'POST ' + a.length; }

        """;

    /// <summary>Lua prelude (after the engine core and JSON preludes): yaapic.crypto, yaapic.http, the call helper.</summary>
    internal const string LuaPlugPrelude = """
        do
          local host = __host
          yaapic.crypto = { sha256 = function(text) return host('sha256', tostring(text)) end }
          yaapic.http = { send = function(req) host('sleep', yaapic.json.encode(req)); return { status = 200 } end }
          function __call(name, req)
            local fn = _G[name]
            if type(fn) ~= 'function' then
              error('The plugin does not define the function "' .. name .. '"', 0)
            end
            return fn(req)
          end
        end
        """;

    /// <summary>Lua entry script core: the functions the checks call (globals, so __call finds them).</summary>
    internal const string LuaCore = """
        function generate(req) return req.method .. ' ' .. req.url .. ' ' .. yaapic.crypto.sha256(req.url):sub(1, 8) end
        function blocking(req) yaapic.http.send({ url = req.url }); return generate(req) end
        function spin(req) while true do end end
        function alloc(req) local s = string.rep('x', 200 * 1024 * 1024); return 'POST ' .. #s end

        """;
}
