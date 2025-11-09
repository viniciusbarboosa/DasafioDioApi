
# Documentação da API - Desafio de Microsserviços

Este documento detalha os endpoints e funcionalidades dos três microsserviços que compõem a arquitetura do projeto: **Autenticação**, **Estoque** e **Vendas**.

## Arquitetura
- **Autenticacao.API**: Responsável por registrar usuários e emitir tokens de acesso (JWT).
- **Estoque.API**: Gerencia o cadastro e o controle de quantidade de produtos.
- **Vendas.API**: Orquestra o processo de criação de um pedido, comunicando-se com o serviço de Estoque para validação e baixa.

---

## 1. Autenticacao.API

### `AutenticacaoController`
**Rota Base**: `/api/autenticacao`

Este controller gerencia todo o ciclo de vida da identidade do usuário. Ele não requer token para ser acessado.

---

### Endpoints

#### `POST /registrar`
Registra um novo usuário no sistema.

- **Descrição**: Cria um novo usuário no banco de dados. A senha fornecida é processada com o algoritmo **BCrypt** para gerar um hash seguro, garantindo que a senha original nunca seja armazenada.

- **Corpo da Requisição (JSON)**:
  ```json
  {
    "email": "usuario@exemplo.com",
    "senha": "umaSenhaForte123"
  }
  ```

- **Respostas**:
  - **200 OK**: Se o usuário for registrado com sucesso.  
  - **400 Bad Request**: Se o e-mail fornecido já existir na base de dados.

---

#### `POST /login`
Autentica um usuário existente e retorna um token JWT.

- **Descrição**: Valida as credenciais do usuário. Primeiro, busca o usuário pelo e-mail.  
  Se encontrado, compara o hash da senha armazenada com a senha fornecida usando `BCrypt.Verify`.  
  Se a validação for bem-sucedida, gera um **token JWT** contendo as claims (informações) do usuário.

- **Corpo da Requisição (JSON)**:
  ```json
  {
    "email": "usuario@exemplo.com",
    "senha": "umaSenhaForte123"
  }
  ```

- **Respostas**:
  - **200 OK**: Retorna um objeto JSON com o token de acesso.
    ```json
    {
      "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
    }
    ```
  - **401 Unauthorized**: Se o e-mail não for encontrado ou a senha estiver incorreta.

---

## 2. Estoque.API

### `ProdutosController`
**Rota Base**: `/api/produtos`

Este controller é responsável por todas as operações relacionadas ao inventário de produtos.  
Todos os seus endpoints são protegidos e exigem um token JWT válido.

---

### Endpoints

#### `POST /`
Cadastra um novo produto no estoque.

- **Descrição**: Adiciona um novo produto ao banco de dados `estoquedb`.

- **Corpo da Requisição (JSON)**:
  ```json
  {
    "nome": "Notebook Gamer",
    "descricao": "Notebook com RTX 4090",
    "preco": 15000.00,
    "quantidadeEmEstoque": 10
  }
  ```

- **Respostas**:
  - **201 Created**: Se o produto for criado com sucesso, retorna os dados do produto criado.  
  - **400 Bad Request**: Se os dados fornecidos forem inválidos.

---

#### `GET /{id}`
Consulta os detalhes de um produto específico.

- **Descrição**: Retorna todas as informações de um produto com base no seu `id`.

- **Parâmetros de Rota**:
  - `id` *(inteiro)*: O ID do produto a ser consultado.

- **Respostas**:
  - **200 OK**: Retorna os dados do produto.  
  - **404 Not Found**: Se nenhum produto com o `id` fornecido for encontrado.

---

#### `PATCH /{id}/dar-baixa`
Subtrai uma quantidade do estoque de um produto.

- **Descrição**: Endpoint específico para efetivar a baixa de estoque.  
  Ele recebe um `id` de produto e a quantidade a ser subtraída.  
  Possui uma verificação de segurança para impedir que o estoque se torne negativo.

- **Parâmetros de Rota**:
  - `id` *(inteiro)*: O ID do produto a ser atualizado.

- **Corpo da Requisição (JSON)**:
  ```json
  {
    "quantidade": 2
  }
  ```

- **Respostas**:
  - **204 No Content**: Se a baixa de estoque for realizada com sucesso.  
  - **400 Bad Request**: Se a quantidade solicitada for maior que o estoque disponível ou menor/igual a zero.  
  - **404 Not Found**: Se o produto não for encontrado.

---

## 3. Vendas.API

### `VendasController`
**Rota Base**: `/api/vendas`

Este controller orquestra o fluxo de criação de um novo pedido.  
Todos os seus endpoints são protegidos e exigem um token JWT válido.

---

### Endpoints

#### `POST /`
Cria um novo pedido, validando e dando baixa no estoque de forma síncrona.

- **Descrição**: Este é um endpoint complexo que executa um fluxo de múltiplos passos para garantir a consistência da transação:
  1. **Propagação do Token**: O controller extrai o token JWT da requisição de entrada e o utiliza para fazer chamadas autenticadas ao **Estoque.API**.
  2. **Validação de Estoque**: Para cada item no pedido, ele faz uma chamada `GET /api/produtos/{id}` ao **Estoque.API** para verificar se a quantidade solicitada está disponível e para obter o preço unitário atual.  
     Se qualquer item tiver estoque insuficiente, a operação inteira é abortada.
  3. **Persistência do Pedido**: Se todos os itens forem validados, o pedido é salvo no banco de dados `vendasdb`.
  4. **Efetivação da Baixa**: Após salvar o pedido, o controller itera novamente sobre os itens e faz uma chamada `PATCH /api/produtos/{id}/dar-baixa` para cada um, efetivamente subtraindo a quantidade do estoque.

- **Corpo da Requisição (JSON)**:
  ```json
  {
    "itens": [
      { "produtoId": 1, "quantidade": 1 },
      { "produtoId": 3, "quantidade": 5 }
    ]
  }
  ```

- **Respostas**:
  - **201 Created**: Se o pedido for criado e a baixa no estoque for realizada com sucesso para todos os itens.  
  - **400 Bad Request**: Se a validação inicial de estoque falhar para qualquer um dos itens.  
  - **207 Multi-Status**: Um status de sucesso parcial.  
    Ocorre em um cenário crítico onde o pedido foi salvo com sucesso, mas a chamada para dar baixa no estoque falhou  
    (por exemplo: o **Estoque.API** ficou indisponível entre a validação e a baixa).  
  
