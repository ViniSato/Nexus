# Contexto do Projeto Nexos

Este documento é a referência central de contexto para os próximos desenvolvimentos do Nexos. Consulte-o antes de implementar qualquer funcionalidade e siga também os prompts específicos fornecidos para cada etapa.

## Visão do produto

O Nexos é uma aplicação web de planejamento e organização compartilhada, inicialmente voltada para casais, com possibilidade de expansão para famílias e pessoas que compartilham uma residência.

Seu objetivo é centralizar a organização financeira, os compromissos e o planejamento compartilhado em uma única plataforma.

## Escopo do MVP

O MVP contempla:

1. Cadastro e login de usuários.
2. Criação de grupos e associação entre membros.
3. Dashboard compartilhado.
4. Cadastro, edição, exclusão e consulta de despesas.
5. Agenda compartilhada de compromissos.
6. Cadastro de receitas.
7. Cadastro de despesas recorrentes.
8. Configuração de saldo inicial.
9. Projeção financeira mensal para 3, 6 e 12 meses.

Implemente somente o escopo solicitado no prompt da etapa atual. Não antecipe funcionalidades de etapas futuras.

## Tecnologias obrigatórias

- .NET 10 e ASP.NET Core Web API.
- C#.
- PostgreSQL.
- Entity Framework Core com Npgsql.
- ASP.NET Core Identity com identificadores `Guid`.
- JWT para autenticação.
- HTML, CSS, Bootstrap 5 e JavaScript puro no frontend.
- Fetch API para comunicação entre frontend e backend.
- Swagger/OpenAPI.
- xUnit para testes.

## Arquitetura

Utilize Clean Architecture simplificada, com as seguintes camadas:

- `Nexos.Domain`
- `Nexos.Application`
- `Nexos.Infrastructure`
- `Nexos.API`

O frontend deve ser servido pelo próprio projeto `Nexos.API`, utilizando a pasta `wwwroot`.

Mantenha as responsabilidades separadas entre as camadas e evite abstrações desnecessárias.

## Regras de implementação

- Não utilizar MongoDB.
- Não utilizar microsserviços.
- Não utilizar MediatR, AutoMapper, Redis ou Kafka.
- Utilizar `decimal` para valores financeiros.
- Utilizar GUID como identificador.
- Utilizar DTOs na comunicação com a API.
- Validar todas as entradas.
- No backend, verificar se o usuário pertence ao grupo antes de permitir acesso ou alteração dos dados desse grupo.
- Utilizar `async`/`await` nas operações de I/O.
- Utilizar migrations do Entity Framework Core para alterações de banco de dados.
- Não implementar funcionalidades com dados falsos ou estáticos.

## Regras do planejamento financeiro

- O saldo inicial do grupo possui uma data de referência e representa o saldo ao fim desse dia.
- A projeção começa no mês corrente. Lançamentos realizados após a data de referência ajustam o saldo inicial projetado.
- Receitas são previsões até que uma ocorrência seja registrada como recebida, vinculando a data prevista da ocorrência, a data efetiva de recebimento e o valor recebido.
- Despesas possuem data de pagamento opcional para separar valores realizados de valores previstos.
- Uma despesa efetiva pode ser vinculada explicitamente a uma despesa recorrente; ocorrências vinculadas não são projetadas novamente.
- Despesas recorrentes possuem data de início. A primeira ocorrência usa o dia de vencimento configurado em ou após essa data; dias inexistentes no mês são ajustados para o último dia.
- Projeções aceitam horizontes de 3, 6 ou 12 meses e identificam separadamente valores realizados e previstos, sempre como estimativas.

## Forma de desenvolvimento

Implemente o projeto incrementalmente, seguindo os prompts fornecidos pelo desenvolvedor. Não amplie o escopo da etapa por conta própria.

Após cada implementação:

1. Executar o build.
2. Corrigir erros encontrados.
3. Executar os testes existentes.
4. Informar os arquivos criados ou alterados.
5. Explicar como executar e validar a implementação.

Atualize este documento somente quando uma mudança de contexto ou decisão de projeto for solicitada ou necessária.
