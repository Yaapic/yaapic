// HTTPie code generator (plugin API 1): called with { method, url, headers, body, authNote }, returns the command text.

function quote(text) {
  return "'" + String(text).split("'").join("'\\''") + "'";
}

function generateHttpie(request) {
  const body = request.body;
  const headers = request.headers.map((h) => h.name + ":" + h.value);
  const hasContentType = request.headers.some((h) => h.name.toLowerCase() === "content-type");
  if (body.kind === "text" && body.contentType && !hasContentType) {
    headers.push("Content-Type:" + body.contentType);
  }

  const args = ["http"];
  if (body.kind === "form") {
    args.push("--form");
  } else if (body.kind === "multipart") {
    args.push("--multipart");
  } else if (body.kind === "text") {
    args.push("--raw", quote(body.text));
  }

  args.push(request.method, quote(request.url));
  for (const header of headers) {
    args.push(quote(header));
  }

  if (body.kind === "form") {
    for (const field of body.fields) {
      args.push(quote(field.name + "=" + field.value));
    }
  } else if (body.kind === "multipart") {
    for (const part of body.parts) {
      args.push(quote(part.filePath ? part.name + "@" + part.filePath : part.name + "=" + part.value));
    }
  } else if (body.kind === "file") {
    args.push("<", quote(body.path));
  }

  const lines = request.authNote ? ["# " + request.authNote] : [];
  lines.push(args.join(" "));
  return lines.join("\n");
}
