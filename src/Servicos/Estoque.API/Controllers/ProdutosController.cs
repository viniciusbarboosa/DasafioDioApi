using Estoque.API.Data;
using Estoque.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace Estoque.API.Controllers
{
    [ApiController]
    [Route("api/produtos")]
    [Authorize]
    public class ProdutosController : ControllerBase
    {
        private readonly EstoqueDbContext _context;

        public ProdutosController(EstoqueDbContext context)
        {
            _context = context;
        }

        [HttpPost]
        public async Task<IActionResult> CadastrarProduto([FromBody] Produto produto)
        {
            if (produto == null)
            {
                return BadRequest("Dados inválidos.");
            }

            _context.Produtos.Add(produto);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(ObterProdutoPorId), new { id = produto.Id }, produto);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> ObterProdutoPorId(int id)
        {
            var produto = await _context.Produtos.FindAsync(id);
            if (produto == null)
            {
                return NotFound();
            }
            return Ok(produto);
        }


        [HttpPatch("{id}/dar-baixa")]
        public async Task<IActionResult> DarBaixaEstoque(int id, [FromBody] BaixaEstoqueRequest request)
        {
            if (request.Quantidade <= 0)
            {
                return BadRequest("A quantidade para dar baixa deve ser maior que zero.");
            }

            var produto = await _context.Produtos.FindAsync(id);

            if (produto == null)
            {
                return NotFound($"Produto com ID {id} não encontrado.");
            }

            // Verificação de segurança final para evitar estoque negativo
            if (produto.QuantidadeEmEstoque < request.Quantidade)
            {
                return BadRequest($"Estoque insuficiente para o produto '{produto.Nome}'. Solicitado: {request.Quantidade}, Disponível: {produto.QuantidadeEmEstoque}.");
            }

            //FAZ BAIXA NO ESTOQUE
            produto.QuantidadeEmEstoque -= request.Quantidade;

            _context.Produtos.Update(produto);
            await _context.SaveChangesAsync();
            
            return NoContent();
        }
    }
}