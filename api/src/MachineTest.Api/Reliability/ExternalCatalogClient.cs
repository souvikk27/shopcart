namespace MachineTest.Api.Reliability;

public sealed class ExternalCatalogClient(HttpClient httpClient)
{
    public async Task<HttpResponseMessage> GetAsync(string sku, CancellationToken cancellationToken) => await httpClient.GetAsync($"catalog/{Uri.EscapeDataString(sku)}", cancellationToken);
}
