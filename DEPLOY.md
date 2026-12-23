# Deploy — BarberShop (Api + Web)

Continua com **duas imagens** (`ghcr.io/enzo-allebrand/barbershop-api` e `ghcr.io/enzo-allebrand/barbershop-web`),
publicadas pelo workflow `.github/workflows/deploy.yml`, que roda `docker compose pull && docker compose up -d` em
`/opt/stack/apps/barbershop` na VPS. **Nenhuma variável nova é obrigatória**; o que muda está abaixo.

> **Repositório público.** Nenhum segredo fica no git (`appsettings*.json` são ignorados). Connection string e
> `Jwt__Secret` ficam só em variáveis de ambiente / `.env` da VPS. A API se recusa a subir fora de Development com
> chave JWT curta (< 32 bytes) ou de exemplo (contendo `SUBSTITUA` ou `troque`).

## 1. O que muda neste deploy

| Item | Efeito |
| :--- | :--- |
| Migration `AddLogErroELogOperacoes` | Roda sozinha na subida da API (`Database.Migrate()`): cria as tabelas `LogErro` e `LogOperacoes`. Só cria; não altera nem apaga dados. |
| Formato do token | Quem estiver logado precisará entrar de novo (uma vez). |
| Rotas de login | `Usuarios/Logar` → `Login/Logar`, `Usuarios/LogarAdmin` → `Login/LogarAdmin`. Web e API devem subir juntos (mesmo commit). |
| Contrato das respostas | `{ status, data, message, token, codigoErro }`. Web e API do mesmo commit. |
| `/health` | Novo endpoint anônimo da API, confere a conexão com o banco. |

## 2. Variáveis de ambiente (iguais às atuais)

### `api`
| Variável | Obrigatória | Observação |
| :--- | :--- | :--- |
| `ConnectionStrings__DefaultConnection` | sim | Postgres da aplicação |
| `Jwt__Secret` | sim | ≥ 32 bytes aleatórios (`openssl rand -base64 48`). Trocar invalida as sessões. |
| `Cors__AllowedOrigins__0` (`__1`...) | sim | URL pública do Web |
| `Jwt__Issuer` / `Jwt__Audience` / `Jwt__ExpirationMinutes` | não | padrões `BarberShop.Api` / `BarberShop.Web` / `480` (validade do token, renovada a cada resposta) |
| `Jwt__SessaoMaximaHoras` | não | padrão `12`: teto da sessão a partir do login (a renovação automática nunca passa dele) |

### `web`
| Variável | Obrigatória | Observação |
| :--- | :--- | :--- |
| `ApiBaseUrl` | sim | URL pública da API |

## 3. Passo a passo (VPS)
1. Merge na `master` (ou rodar o workflow manualmente): as imagens novas são publicadas e a VPS faz `pull` + `up -d`.
2. Acompanhar a subida da API: `docker compose logs -f <servico-api>` — a migration roda antes de aceitar requisições.
3. Conferir:
   - `curl https://<api>/health` → `Healthy`;
   - login de cliente e do painel administrativo;
   - um agendamento de teste e a aprovação no painel.
4. (Opcional) conferir as tabelas: `SELECT COUNT(*) FROM "LogOperacoes";` deve crescer a cada operação.

### Rollback
Voltar as duas imagens para o `sha` anterior no compose da VPS (`barbershop-api:<sha>` e `barbershop-web:<sha>`) e
`docker compose up -d`. As tabelas `LogErro`/`LogOperacoes` podem ficar (a versão antiga as ignora). Para removê-las,
volte o banco para a migration anterior, `AddFuncionarios`, com a connection string de produção em
`ConnectionStrings__DefaultConnection`:
`dotnet tool run dotnet-ef database update AddFuncionarios --project App.Persistence --startup-project App.Api`.

## 4. Pontos de atenção
- **Proxy reverso e rate limit:** a API limita requisições por IP (`RemoteIpAddress`). Atrás de proxy, todos os
  clientes aparecem com o IP do proxy e dividem o mesmo limite (login: 15/min). Se isso acontecer, habilitar
  `UseForwardedHeaders` na API (como no psico-app-db) e garantir que o proxy sobrescreva `X-Forwarded-For`.
- **Upload de foto de perfil:** até 2 MB; o proxy precisa aceitar esse tamanho na rota da API.
- **Expurgo dos logs:** `LogErro` e `LogOperacoes` não são apagados pela aplicação; limpar periodicamente direto no banco
  se o volume crescer.
