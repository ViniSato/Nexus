# Nexos

Aplicação web de planejamento financeiro e organização compartilhada. A API ASP.NET Core serve também o frontend da pasta `wwwroot`.

## Requisitos

- .NET 10 SDK para execução local, testes e migrations.
- PostgreSQL acessível pela aplicação. O Neon pode ser usado como banco hospedado.
- Docker para criar e executar a imagem.

## Configuração

A aplicação lê os valores abaixo do ambiente. Não grave connection strings, senhas ou chaves no código, em `appsettings*.json` ou na imagem Docker.

| Variável | Obrigatória | Descrição |
| --- | --- | --- |
| `NEXOS_CONNECTION_STRING` | Sim | Connection string no formato Npgsql. Para Neon, use TLS (`SSL Mode=Require`) e os dados da tela **Connect**. |
| `NEXOS_JWT_KEY` | Sim | Chave JWT com pelo menos 32 bytes UTF-8. Gere uma chave aleatória forte e mantenha-a como segredo. |
| `NEXOS_JWT_ISSUER` | Não | Emissor do token. Padrão: `Nexos`. |
| `NEXOS_JWT_AUDIENCE` | Não | Público do token. Padrão: `Nexos.Client`. |
| `NEXOS_JWT_EXPIRES_MINUTES` | Não | Expiração entre 1 e 1440 minutos. Padrão: `60`. |
| `PORT` | Não | Porta TCP para binding. Render fornece essa variável; Docker usa `10000` quando ela não está definida. |

O formato da connection string Npgsql é `Host=...;Port=5432;Database=...;Username=...;Password=...;SSL Mode=Require;Channel Binding=Require`. Use os valores privados gerados pelo Neon; para o serviço web, o endpoint pooled do Neon pode ser usado. Para migrations, prefira a conexão direta do Neon. Nunca substitua os marcadores por credenciais em um arquivo versionado.

Exemplo para gerar uma chave temporária no PowerShell e mantê-la somente na sessão:

```powershell
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
$env:NEXOS_JWT_KEY = [Convert]::ToBase64String($bytes)
$env:NEXOS_CONNECTION_STRING = Read-Host "Connection string Npgsql"
```

Configure esses valores em um gerenciador de segredos no ambiente de publicação. A chave JWT deve permanecer estável entre reinicializações; alterá-la invalida os tokens emitidos anteriormente.

## Aplicar migrations

As migrations não são aplicadas automaticamente quando a API inicia. Configure `NEXOS_CONNECTION_STRING` com uma conexão direta ao banco, então, na raiz do repositório, execute:

```powershell
dotnet tool restore
dotnet ef database update --project Nexos.Infrastructure --startup-project Nexos.API --context NexosDbContext
```

O projeto inclui um `IDesignTimeDbContextFactory`; o comando de migration precisa da connection string, mas não da chave JWT. Em produção, aplique as migrations antes de direcionar tráfego para uma versão que dependa delas. Não use a connection string pooled para migrations.

## Execução local

Defina `NEXOS_CONNECTION_STRING` e `NEXOS_JWT_KEY` no ambiente e execute:

```powershell
dotnet restore Nexos.sln
dotnet run --project Nexos.API
```

Abra a URL HTTP/HTTPS exibida pelo `dotnet run`. Em ambiente `Development`, o Swagger fica disponível em `/swagger`. Os testes usam SQLite em memória e não precisam de um PostgreSQL externo.

Para build e testes:

```powershell
dotnet build Nexos.sln
dotnet test Nexos.sln
```

## Executar com Docker

Defina as variáveis obrigatórias no PowerShell conforme a seção de configuração e, na raiz:

```powershell
docker build -t nexos:local .
docker run --rm -p 10000:10000 `
  -e "PORT=10000" `
  -e "NEXOS_CONNECTION_STRING=$env:NEXOS_CONNECTION_STRING" `
  -e "NEXOS_JWT_KEY=$env:NEXOS_JWT_KEY" `
  nexos:local
```

Acesse `http://localhost:10000`. Se configurar emissor, público ou expiração não padrão no host, passe também as variáveis correspondentes com `-e`. O container usa o ambiente `Production`, não habilita Swagger e serve a interface web. O `.dockerignore` impede que arquivos de ambiente, `bin` e `obj` sejam incluídos no contexto da imagem.

## Publicar no Render com Neon

1. Crie um **Web Service** ligado ao repositório e selecione **Docker** como runtime. O `Dockerfile` está na raiz.
2. Configure o health check path como `/api/health`.
3. Adicione no painel do serviço `NEXOS_CONNECTION_STRING` e `NEXOS_JWT_KEY` como segredos. Configure `NEXOS_JWT_ISSUER`, `NEXOS_JWT_AUDIENCE` e `NEXOS_JWT_EXPIRES_MINUTES` somente se quiser sobrescrever os padrões. Não defina uma porta fixa: o serviço lê `PORT` e faz bind em `0.0.0.0`.
4. No Neon, crie/seleciona o banco e copie a connection string; assegure TLS. Use a conexão direta para o comando de migrations acima e a conexão pooled para a API se necessário.
5. Aplique as migrations antes do primeiro deploy. Para versões futuras, execute o mesmo comando contra o Neon antes de promover a versão que usa o novo schema.
6. Faça deploy e confirme que `/api/health` retorna `200` com `{"status":"Healthy"}`. Esse endpoint verifica a conectividade com o banco; indisponibilidade do PostgreSQL retorna `503`.
7. Valide o fluxo de demonstração abaixo. Swagger permanece desabilitado em `Production`.

O Render termina TLS na borda; por isso a aplicação não tenta redirecionar o HTTP interno do container para HTTPS. A URL pública do serviço continua sendo HTTPS.

## Endpoints e validações revisadas

- `POST /api/auth/register` e `POST /api/auth/login` são públicos; `GET /api/auth/me` e os endpoints de negócio exigem JWT. Senhas são gerenciadas pelo ASP.NET Core Identity.
- Os serviços verificam associação ao grupo antes de ler ou alterar dados; os controllers de negócio também exigem autenticação.
- Valores financeiros usam `decimal`, precisão PostgreSQL `numeric(18,2)` e validação positiva. A projeção é calculada no backend, separa realizado de previsto e não conta novamente ocorrências recorrentes vinculadas a despesas efetivas.
- O health check consulta o banco; ele não substitui monitoramento, backups ou alertas do provedor.

## Checklist de publicação e demonstração

- [ ] Segredos definidos no Render e ausentes do repositório, da imagem e dos logs.
- [ ] Connection string Neon correta, TLS habilitado e região do banco adequada ao serviço.
- [ ] Migrations aplicadas ao banco de destino.
- [ ] Deploy concluído e `/api/health` retornando `200`.
- [ ] Cadastro e login testados; `GET /api/auth/me` funciona com token e rejeita requisição sem token.
- [ ] Grupo criado, convite gerado e associação validada com outro usuário.
- [ ] Despesa, receita, recorrência e compromisso testados com dados do banco.
- [ ] Projeção e dashboard revisados para o grupo correto e identificados como estimativas.
- [ ] Plano/custos do Render e Neon, limites e política de backup conferidos antes de compartilhar a demonstração.
