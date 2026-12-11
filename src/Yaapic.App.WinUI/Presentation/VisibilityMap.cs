using Microsoft.UI.Xaml;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.ViewModels.Responses;
using Yaapic.ViewModels.Shell;

namespace Yaapic.App.WinUI.Presentation;

/// <summary>Visibility helpers used through <c>x:Bind</c> function binding.</summary>
public static class VisibilityMap
{
    /// <summary>Gets <see cref="Visibility.Visible"/> when <paramref name="value"/> is <see langword="null"/>.</summary>
    /// <param name="value">The value to test.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenNull(object? value) => value is null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when neither the globals nor an environment is edited.</summary>
    /// <param name="editingGlobals">Whether the globals are edited.</param>
    /// <param name="environment">The edited environment, if any.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenNeither(bool editingGlobals, object? environment) =>
        !editingGlobals && environment is null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Returns <see cref="Visibility.Visible"/> when the value is not null.</summary>
    /// <param name="value">The value to test.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenNotNull(object? value) => value is null ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Returns true when the value is not null.</summary>
    /// <param name="value">The value to test.</param>
    /// <returns>Whether the value is set.</returns>
    public static bool IsNotNull(object? value) => value is not null;

    /// <summary>Gets whether <paramref name="text"/> holds a message.</summary>
    /// <param name="text">The text to test.</param>
    /// <returns><see langword="true"/> when the text is not empty.</returns>
    public static bool HasText(string? text) => !string.IsNullOrEmpty(text);

    /// <summary>Gets <see cref="Visibility.Visible"/> when <paramref name="text"/> is not empty.</summary>
    /// <param name="text">The text to test.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenText(string? text) => string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Gets <see cref="Visibility.Visible"/> when <paramref name="value"/> is <see langword="true"/>.</summary>
    /// <param name="value">The flag to test.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenTrue(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when <paramref name="value"/> is <see langword="false"/>.</summary>
    /// <param name="value">The flag to test.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenFalse(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Gets <see cref="Visibility.Visible"/> when <paramref name="count"/> is above zero.</summary>
    /// <param name="count">The count to test.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenPositive(int count) => count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when either of the first two flags and the third flag are <see langword="true"/>.</summary>
    /// <param name="first">The first flag.</param>
    /// <param name="second">The second flag.</param>
    /// <param name="open">The flag that must also be set.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenOpen(bool first, bool second, bool open) => (first || second) && open ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the value is not <see langword="null"/> and the flag is <see langword="true"/>.</summary>
    /// <param name="value">The value to test.</param>
    /// <param name="shown">The flag that must also be set.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenShown(object? value, bool shown) => value is not null && shown ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when either flag is <see langword="true"/>.</summary>
    /// <param name="first">The first flag.</param>
    /// <param name="second">The second flag.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenEither(bool first, bool second) => first || second ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when neither flag is <see langword="true"/>.</summary>
    /// <param name="first">The first flag.</param>
    /// <param name="second">The second flag.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenNeitherFlag(bool first, bool second) => first || second ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the body is raw text.</summary>
    /// <param name="kind">The body kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenRaw(BodyKind kind) => kind == BodyKind.Raw ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the body is GraphQL.</summary>
    /// <param name="kind">The body kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenGraphQl(BodyKind kind) => kind == BodyKind.GraphQl ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the body is url-encoded.</summary>
    /// <param name="kind">The body kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenUrlEncoded(BodyKind kind) => kind == BodyKind.UrlEncoded ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the body is multipart form-data.</summary>
    /// <param name="kind">The body kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenFormData(BodyKind kind) => kind == BodyKind.FormData ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the body is a binary file.</summary>
    /// <param name="kind">The body kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenBinary(BodyKind kind) => kind == BodyKind.Binary ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when no authentication is selected.</summary>
    /// <param name="kind">The authentication kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenNoAuth(AuthKind kind) => kind == AuthKind.None ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for Basic authentication.</summary>
    /// <param name="kind">The authentication kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenBasicAuth(AuthKind kind) => kind == AuthKind.Basic ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for Bearer authentication.</summary>
    /// <param name="kind">The authentication kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenBearerAuth(AuthKind kind) => kind == AuthKind.Bearer ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for API key authentication.</summary>
    /// <param name="kind">The authentication kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenApiKeyAuth(AuthKind kind) => kind == AuthKind.ApiKey ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for OAuth 2.0 authentication.</summary>
    /// <param name="kind">The authentication kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenOAuth2Auth(AuthKind kind) => kind == AuthKind.OAuth2 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for the username and password kinds (Basic and Digest).</summary>
    /// <param name="kind">The authentication kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenUserPasswordAuth(AuthKind kind) =>
        kind is AuthKind.Basic or AuthKind.Digest ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for Digest authentication.</summary>
    /// <param name="kind">The authentication kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenDigestAuth(AuthKind kind) => kind == AuthKind.Digest ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for JWT authentication.</summary>
    /// <param name="kind">The authentication kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenJwtAuth(AuthKind kind) => kind == AuthKind.Jwt ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for AWS Signature v4 authentication.</summary>
    /// <param name="kind">The authentication kind.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenAwsV4Auth(AuthKind kind) => kind == AuthKind.AwsV4 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for a single-line plugin field shown as plain text.</summary>
    /// <param name="secret">Whether the field is a secret.</param>
    /// <param name="revealed">Whether a secret is revealed.</param>
    /// <param name="multiline">Whether the field is multi-line.</param>
    /// <param name="choice">Whether the field is a choice.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenPlainField(bool secret, bool revealed, bool multiline, bool choice) =>
        !multiline && !choice && (!secret || revealed) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for a plugin secret field that is masked.</summary>
    /// <param name="secret">Whether the field is a secret.</param>
    /// <param name="revealed">Whether the secret is revealed.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenMaskedField(bool secret, bool revealed) => secret && !revealed ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the panel shows a response.</summary>
    /// <param name="state">The panel state.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenCompleted(ResponseState state) => state == ResponseState.Completed ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the panel has nothing to show.</summary>
    /// <param name="state">The panel state.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenEmpty(ResponseState state) => state == ResponseState.Empty ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> while a request is in flight.</summary>
    /// <param name="state">The panel state.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenSending(ResponseState state) => state == ResponseState.Sending ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the request failed.</summary>
    /// <param name="state">The panel state.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenFailed(ResponseState state) => state == ResponseState.Failed ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the warning is set and the panel is not empty.</summary>
    /// <param name="warning">The unresolved-variables warning.</param>
    /// <param name="state">The panel state.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenWarning(string? warning, ResponseState state) =>
        warning is not null && state != ResponseState.Empty ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for the success icon of the status chip.</summary>
    /// <param name="category">The class of the status code.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenSuccessStatus(StatusCategory category) => category == StatusCategory.Success ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for the client-error icon of the status chip.</summary>
    /// <param name="category">The class of the status code.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenClientErrorStatus(StatusCategory category) => category == StatusCategory.ClientError ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for the server-error icon of the status chip.</summary>
    /// <param name="category">The class of the status code.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenServerErrorStatus(StatusCategory category) => category == StatusCategory.ServerError ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for the information icon of the status chip (1xx and 3xx).</summary>
    /// <param name="category">The class of the status code.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenInfoStatus(StatusCategory category) =>
        category is StatusCategory.Informational or StatusCategory.Redirect ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the list is empty and no filter is typed.</summary>
    /// <param name="count">The number of listed requests.</param>
    /// <param name="filter">The filter text.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenNoSavedRequests(int count, string? filter) =>
        count == 0 && string.IsNullOrWhiteSpace(filter) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> for a folder that is not a collection.</summary>
    /// <param name="isFolder">Whether the row is a folder.</param>
    /// <param name="isCollection">Whether the row is a collection.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenSubfolder(bool isFolder, bool isCollection) =>
        isFolder && !isCollection ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when a filter is typed and nothing matches.</summary>
    /// <param name="count">The number of listed requests.</param>
    /// <param name="filter">The filter text.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenNoMatch(int count, string? filter) =>
        count == 0 && !string.IsNullOrWhiteSpace(filter) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> while the sidebar lists the collection tree.</summary>
    /// <param name="mode">The sidebar mode.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenCollections(SidebarMode mode) => mode == SidebarMode.Collections ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> when the collection tree is shown and empty.</summary>
    /// <param name="mode">The sidebar mode.</param>
    /// <param name="isEmpty">Whether the tree has no collection.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenCollectionsEmpty(SidebarMode mode, bool isEmpty) =>
        mode == SidebarMode.Collections && isEmpty ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets <see cref="Visibility.Visible"/> while the sidebar lists the request history.</summary>
    /// <param name="mode">The sidebar mode.</param>
    /// <returns>The visibility.</returns>
    public static Visibility WhenHistory(SidebarMode mode) => mode == SidebarMode.History ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets the message shown when a filter matches no request.</summary>
    /// <param name="filter">The filter text.</param>
    /// <returns>The message.</returns>
    public static string NoMatchText(string? filter) => Strings.CollectionsNoMatch(filter?.Trim() ?? "");
}
