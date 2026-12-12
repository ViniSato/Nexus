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

### Cadastro e primeiro acesso

- Use nome, e-mail válido e uma senha de 8 a 128 caracteres, incluindo maiúscula (A–Z), minúscula (a–z), número e símbolo. Um `400` no cadastro indica dados recusados; os detalhes ficam em `errors` na resposta da API. Não compartilhe o corpo da requisição: ele contém a senha.
- Com uma sessão válida, a interface consulta o perfil e os grupos. Uma lista vazia é normal para contas novas: a próxima tela permite criar um grupo ou entrar por convite. Se o carregamento falhar, use **Tentar carregar novamente**, sem cadastrar a conta outra vez.
- Ao abrir uma tela ou trocar o grupo, o menu continua disponível. Uma consulta demorada mostra o progresso na região que está sendo atualizada. Consultas rápidas não piscam e a animação respeita a preferência de movimento reduzido do dispositivo.
- Se o login retorna `200` mas `GET /api/groups` retorna `500`, verifique o log da API e se a migration da versão publicada foi aplicada **na mesma branch do banco usada pela aplicação**. O health check testa a conexão, não a versão do schema. Para aplicar migrations, siga a seção **Aplicar migrations** acima; não é necessário apagar o banco nem redefinir senhas.

Para build e testes:

```powershell
dotnet build Nexos.sln
dotnet test Nexos.sln
```

## Controle financeiro por grupo e por pessoa

1. Em **Gerenciar grupo**, informe a data do saldo de referência, as parcelas individuais e a parcela compartilhada. O total é a soma dessas parcelas. No primeiro acesso após atualizar um grupo antigo, o saldo existente está na parcela comum, sem rateio presumido.
2. Em **Despesas**, a recorrência **Única** (padrão) cadastra um lançamento. **Mensal**, **Trimestral** e **Anual** cadastram uma regra de previsão, sem criar um pagamento efetivo. As regras, sua edição e exclusão ficam na mesma tela. Ao realizar um pagamento, registre-o como despesa e vincule à previsão correspondente para não duplicar a ocorrência na projeção. Em **Receitas**, selecione a categoria e o responsável. **Compartilhada · grupo** significa que a movimentação pertence a todos. Receitas previstas não aumentam o caixa até registrar o recebimento; despesas só reduzem o caixa na data de pagamento.
3. Use **Categorias** para criar ou renomear categorias do grupo. As 12 categorias de despesa e 7 de receita predefinidas não podem ser alteradas. Não é possível excluir uma personalizada em uso. Renomear mantém o vínculo por identificador, inclusive nos relatórios.
4. No **Dashboard**, filtre por datas, categoria, pessoas ou somente compartilhadas. O saldo é calculado no fim da data “Até”. O resultado do período é o recebido menos o pago pelas datas efetivas. O histórico também identifica os lançamentos em aberto; limpe a data “De” para consultar todo o histórico até a data final. O comparativo separa o valor de cada pessoa da parcela comum.
   O último bloco do **Dashboard**, **Próximos compromissos do grupo**, separa os **Compromissos de hoje**, com o horário destacado em cada item, dos **Compromissos dos próximos dias**, limitados a cinco. A separação respeita o fuso horário do navegador e só inclui compromissos que ainda não começaram, em ordem de início. O cartão carrega independentemente dos indicadores financeiros: alterar os filtros de caixa não altera a agenda. Se uma consulta falhar, use **Tentar novamente** no próprio bloco ou **Abrir agenda** para consultar a lista completa.
5. Em **Projeção financeira**, escolha 3, 6 ou 12 meses e, opcionalmente, simule variações percentuais nas receitas e despesas previstas. Ex.: `-10` em receitas e `5` em despesas. A tabela distingue o cenário do saldo base e sinaliza meses negativos. Zerar as variações restaura o cenário base. Nada é gravado pela simulação.
6. No **Dashboard** e na projeção, os botões **Baixar PDF** e **Baixar Excel (.xlsx)** ficam no início do resultado, junto do grupo, dos filtros e do período. A exportação inclui os filtros, o período, as tabelas completas e os gráficos do resultado exibido. Os geradores (pdfmake e ExcelJS) carregam sob demanda no navegador, sem enviar os dados a um serviço de conversão.

**Exemplo de compartilhamento:** uma conta de R$ 500,00 atribuída a todos aparece na consulta de Ana, na de Bruno e no consolidado. Selecionar Ana e Bruno não gera duas contas: soma R$ 500,00. Por isso, não some os totais de duas consultas individuais que incluem a parte comum; use o comparativo ou o consolidado.

**Atualização de instalações existentes:** a migration `20261211203249_FinancialClassification` cria o catálogo por grupo, reaproveita as antigas categorias de despesa e mantém o responsável já conhecido das despesas. Receitas antigas ficam em “Outros” e conservam o criador; receitas e recorrências antigas sem titularidade explícita são compartilhadas. Revise as parcelas de saldo e os responsáveis depois de migrar. Antes de publicar, faça backup e teste a migration na base de desenvolvimento com uma conexão **direta**. A API não migra o banco automaticamente.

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
