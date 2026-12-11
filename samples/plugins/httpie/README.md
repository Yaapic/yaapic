# HTTPie sample plugin

A JavaScript plugin (`dev.yaapic.samples.httpie`, no permissions) that shows two extension points:

- **Code generator `httpie`** (`main.js`, function `generateHttpie`): turns the request into an HTTPie command. The method and the
  URL come first, headers are written `Name:value`, a text body is passed with `--raw`, form fields are `name=value`
  (`--form`), multipart parts are `name=value` or `name@path` (`--multipart`), a file body is redirected from the file, and the
  authentication note, when there is one, becomes a leading `#` comment.
- **Snippets** (declared in `plugin.yaml`, no code): `statusok` (post-response, tests the status code) and `logurl`
  (pre-request, logs the method and URL), each in JavaScript and Lua.

## Try it

A plugin folder is named after its id, so copy this folder under that name, then pack it:

```
cp -r samples/plugins/httpie dev.yaapic.samples.httpie
yaapic-cli plugin pack dev.yaapic.samples.httpie
```

This writes `dev.yaapic.samples.httpie-1.0.0.yaapic-plugin`. In Yaapic open **Plugins**, choose **Install from file...** and
pick that file. The **HTTPie (HTTPie sample)** target then appears in the code generation view.
