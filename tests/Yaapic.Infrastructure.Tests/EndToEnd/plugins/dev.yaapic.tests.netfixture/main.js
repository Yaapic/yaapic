// Test fixture: fetches {"token": "..."} from the tokenUrl field and sets it as a bearer header.
function fetchToken(input) {
  const response = yaapic.http.send({ method: "GET", url: input.fields.tokenUrl });
  return { headers: [{ name: "Authorization", value: "Bearer " + JSON.parse(response.body).token }] };
}
