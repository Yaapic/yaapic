using System.Text;
using Yaapic.Core.Http;
using Yaapic.Domain.Http;
using Yaapic.ViewModels.Responses;

namespace Yaapic.ViewModels.Tests.Responses;

public sealed class ResponsePanelSoapFaultTests
{
    private const string Fault11 =
        "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\"><s:Body><s:Fault><faultcode>s:Server</faultcode>"
        + "<faultstring>Boom</faultstring><detail><e>bad</e></detail></s:Fault></s:Body></s:Envelope>";

    private const string Fault12 =
        "<s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\"><s:Body><s:Fault><s:Code><s:Value>s:Receiver</s:Value></s:Code>"
        + "<s:Reason><s:Text xml:lang=\"en\">Oops</s:Text></s:Reason></s:Fault></s:Body></s:Envelope>";

    private static ResponsePanelViewModel Show(string body, string contentType)
    {
        var vm = new ResponsePanelViewModel();
        vm.ShowReport(new SendReport(
            SendResult.Success(new HttpResponseData(
                500, "Error", [new KeyValueEntry("Content-Type", contentType)], Encoding.UTF8.GetBytes(body), TimeSpan.Zero, "https://x.test")),
            []));
        return vm;
    }

    [Fact]
    public void Soap_11_fault_sets_banner_and_detail()
    {
        var vm = Show(Fault11, "text/xml");

        Assert.True(vm.HasSoapFault);
        Assert.Contains("Boom", vm.SoapFaultText);
        Assert.Contains("bad", vm.SoapFaultDetail);
    }

    [Fact]
    public void Soap_12_fault_sets_banner()
    {
        var vm = Show(Fault12, "application/soap+xml");

        Assert.True(vm.HasSoapFault);
        Assert.Contains("Oops", vm.SoapFaultText);
        Assert.Null(vm.SoapFaultDetail);
    }

    [Theory]
    [InlineData("<a><b/></a>", "text/xml")]
    [InlineData("{\"a\":1}", "application/json")]
    public void Other_responses_leave_the_banner_null(string body, string contentType)
    {
        var vm = Show(body, contentType);

        Assert.False(vm.HasSoapFault);
        Assert.Null(vm.SoapFaultText);
        Assert.Null(vm.SoapFaultDetail);
    }

    [Fact]
    public void A_new_response_and_clear_reset_the_banner()
    {
        var vm = Show(Fault11, "text/xml");
        vm.ShowSending();
        Assert.False(vm.HasSoapFault);

        vm = Show(Fault11, "text/xml");
        vm.Clear();
        Assert.Null(vm.SoapFaultText);
    }
}
