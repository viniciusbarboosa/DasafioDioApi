// Usings necessários para o controller
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vendas.API.Data;
using Vendas.API.Models;

using System.Net.Http.Headers;

public class ProdutoDto
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public decimal Preco { get; set; }

    //PRA GARANTIR JSON LIDO CORRETAMENTE MAS NAO E OBRIGATORIO
    [JsonPropertyName("quantidadeEmEstoque")]
    public int QuantidadeEmEstoque { get; set; }
}

[ApiController]
[Route("api/vendas")]
[Authorize] 
public class VendasController : ControllerBase
{
    private readonly VendasDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor; 

    public VendasController(
        VendasDbContext context,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
    }

    [HttpPost]
    public async Task<IActionResult> CriarPedido([FromBody] Pedido novoPedido)
    {

        var token = _httpContextAccessor.HttpContext?.Request.Headers["Authorization"].FirstOrDefault();
        var clienteHttp = _httpClientFactory.CreateClient();
        if (!string.IsNullOrEmpty(token))
        {
            clienteHttp.DefaultRequestHeaders.Authorization = AuthenticationHeaderValue.Parse(token);
        }

        var urlEstoqueApi = _configuration["ServiceUrls:EstoqueApi"];
        var valorTotalPedido = 0m;

        foreach (var item in novoPedido.Itens)
        {
            var respostaValidacao = await clienteHttp.GetAsync($"{urlEstoqueApi}/api/produtos/{item.ProdutoId}");
            if (!respostaValidacao.IsSuccessStatusCode)
            {
                return BadRequest($"Falha ao validar o produto com ID {item.ProdutoId}.");
            }

            var conteudo = await respostaValidacao.Content.ReadAsStringAsync();
            var produtoDoEstoque = JsonSerializer.Deserialize<ProdutoDto>(conteudo, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (produtoDoEstoque == null || produtoDoEstoque.QuantidadeEmEstoque < item.Quantidade)
            {
                return BadRequest($"Estoque insuficiente para o produto ID {item.ProdutoId}.");
            }

            item.PrecoUnitario = produtoDoEstoque.Preco;
            valorTotalPedido += item.PrecoUnitario * item.Quantidade;
        }

        novoPedido.DataPedido = DateTime.UtcNow;
        novoPedido.ValorTotal = valorTotalPedido;
        
        _context.Pedidos.Add(novoPedido);
        await _context.SaveChangesAsync(); 

        try
        {
            foreach (var item in novoPedido.Itens)
            {
                var baixaRequest = new { Quantidade = item.Quantidade };
                var conteudoJson = new StringContent(
                    JsonSerializer.Serialize(baixaRequest),
                    System.Text.Encoding.UTF8,
                    "application/json"
                );

                var respostaBaixa = await clienteHttp.PatchAsync(
                    $"{urlEstoqueApi}/api/produtos/{item.ProdutoId}/dar-baixa",
                    conteudoJson
                );

                if (!respostaBaixa.IsSuccessStatusCode)
                {
                    return StatusCode(207, new { Pedido = novoPedido, Aviso = $"Pedido criado com sucesso, mas FALHOU ao dar baixa no estoque do produto ID {item.ProdutoId}. Requer intervenção manual." });
                }
            }
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(207, new { Pedido = novoPedido, Aviso = "Pedido criado com sucesso, mas o serviço de estoque ficou indisponível para efetivar a baixa. Requer intervenção manual." });
        }

        return CreatedAtAction(nameof(CriarPedido), new { id = novoPedido.Id }, novoPedido);
    }
}