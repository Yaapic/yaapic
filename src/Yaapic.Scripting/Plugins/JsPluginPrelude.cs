namespace Yaapic.Scripting.Plugins;

/// <summary>The JavaScript plugin prelude (ADR 0033): evaluated after <c>JsPrelude.Core</c>, which provides <c>console</c> and <c>__host</c>.</summary>
internal static class JsPluginPrelude
{
    /// <summary>The <c>yaapic</c> object of a plugin and <c>__pluginInvoke</c>.</summary>
    internal const string Source = """
        (() => {
          'use strict';
          const h = globalThis.__host;
          const hash = (algorithm) => (text) => h('crypto.hash', { algorithm, text: String(text) });
          const hmac = (base64) => (algorithm, key, data) => h('crypto.hmac', { algorithm, key: String(key), data: String(data), base64 });
          const send = (request) => {
            const r = h('http.send', request);
            const lower = {};
            for (const k of Object.keys(r.headers)) {
              lower[k.toLowerCase()] = r.headers[k];
            }
            const headers = Object.freeze({
              get: (name) => lower[String(name).toLowerCase()] ?? null,
              all: () => ({ ...r.headers }),
            });
            return Object.freeze({ status: r.status, headers, body: r.body, truncated: r.truncated });
          };
          const yaapic = {
            plugin: Object.freeze(h('plugin.info')),
            crypto: Object.freeze({ sha256: hash('sha256'), sha512: hash('sha512'), hmac: hmac(false), hmacBase64: hmac(true) }),
            base64: Object.freeze({
              encode: (text) => h('base64.encode', { text: String(text) }),
              decode: (text) => h('base64.decode', { text: String(text) }),
            }),
            uuid: () => h('uuid'),
            time: Object.freeze({ now: () => h('time.now') }),
            http: Object.freeze({ send }),
          };
          Object.defineProperty(globalThis, 'yaapic', { value: Object.freeze(yaapic) });

          const invoke = async (name, inputJson) => {
            const fn = typeof name === 'string' ? globalThis[name] : undefined;
            if (typeof fn !== 'function') {
              throw new Error(`The plugin has no function ${name}.`);
            }
            const text = JSON.stringify(await fn(JSON.parse(inputJson)));
            return text === undefined ? 'null' : text;
          };
          Object.defineProperty(globalThis, '__pluginInvoke', { value: invoke });
        })();
        """;
}
