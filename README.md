# FRC Scout Intelligence

Plataforma de scouting, estratégia e inteligência competitiva para equipes da FIRST Robotics Competition. O MVP está configurado para o jogo **REBUILT 2026**, com regras de temporada isoladas para permitir novos jogos.

## Início limpo — temporadas 2026 e 2027

Os cadastros de equipes são mantidos por temporada. A inicialização do servidor não recria dados de demonstração nem itens excluídos. Partidas, eventos e observações começam vazios em uma nova instalação.

- **Equipes:** selecione 2026 ou 2027 para cadastrar ou excluir uma equipe. A exclusão afeta apenas a temporada selecionada e seus indicadores. Equipes ligadas a partidas ou Pit precisam ter esses vínculos removidos primeiro.
- **Indicadores:** avaliação qualitativa local de 0 a 100. Antes da primeira avaliação, todos os campos estão zerados e o perfil aparece como **Não avaliado**. Isso não significa desempenho ruim. Revise as notas e confirme a avaliação antes de salvar.
- **Parceiros ideais:** requer a equipe-base e pelo menos duas parceiras avaliadas na mesma temporada. Não classifica equipes ainda não avaliadas.
- **Partidas e análises:** selecione o regional, monte os seis robôs e registre scouting individual. Rankings e combinações só consideram observações existentes no regional.
- **Formulário Scout:** configure os itens de 2027 antes da coleta, sem assumir regras ou pontuações de um jogo ainda não configurado.
- **Consulta API:** consulta separada dos dados brasileiros do Statbotics, começando em 2026. Não cadastra equipes nem altera seus indicadores, partidas ou relatórios.

A disponibilidade de equipes no catálogo de 2027 não confirma inscrição nem participação oficial em um regional. Os nomes e cadastros existentes são preservados; suas avaliações devem vir da equipe de scouting.

A ferramenta administrativa em `tools/SeasonReset` faz inventário, backup verificado e limpeza com controle de concorrência. Backups locais ficam em `Backups/`, fora do Git e das imagens Docker. Consulte `tools/SeasonReset/README.md` antes de qualquer recuperação.

## Fluxo profissional por partida

1. Cadastre a partida escolhendo exatamente três equipes RED e três BLUE.
2. Abra a partida na agenda para acessar a central com as seis estações.
3. Em cada robô, consulte a situação do Pit Scouting e abra o Match Scouting individual.
4. Registre tentativas, acertos, ciclos, defesa, pilotagem, falhas, penalidades e evidências pós-partida.
5. A central mostra a cobertura de relatórios da partida; as análises são atualizadas com os registros persistidos.

Se uma partida for montada incorretamente, um `ADMIN` pode usar a lixeira na agenda. A exclusão remove também os ScoutReports e as atribuições daquela partida. Na tela Competição, a lixeira do regional remove o evento e, em cascata, suas partidas, ScoutReports, PitScoutReports e atribuições. As duas operações exigem confirmação explícita na interface e são registradas na auditoria.

O analisador de combinações usa média e mediana para reduzir o efeito de uma partida atípica. O ranking de decisão combina projeção, cobertura de capacidades, sinergia, confiabilidade, consistência e confiança da amostra. Os resultados explicam qual robô lidera o ataque e qual cobre defesa ou fim de jogo, além de alertar quando ainda existem poucos relatórios.

O frontend renova automaticamente o access token com o refresh token. Se ambos expirarem, a sessão é encerrada e o usuário volta para o login sem deixar as telas operacionais em um estado de erro genérico.

## Arquitetura

### Scouting padrão e análises

O formulário de partidas abre na avaliação rápida com 14 critérios comuns: as 12 categorias de locomoção, driver, cycle time, pontuação, eficiência, consistência, autônomo, defesa, endgame, penalidades, confiabilidade e cooperação, mais ataque e rapidez. A escala vai de Baixo a Altíssimo; respostas ausentes permanecem não observadas. Penalidades indica frequência de faltas: maior é pior.

A última partida anterior do robô no evento aparece como referência. “Manter notas da última partida” copia apenas as avaliações qualitativas para revisão; contagens e tempos precisam ser observados novamente. Cada partida e scout mantém seu próprio relatório. Reabrir a mesma partida permite editar esse relatório.

Em Formulário Scout, selecione a temporada para acrescentar critérios. Os critérios comuns são permanentes; rascunhos desativam apenas os itens adicionais. Alterar o tipo de um item cria um novo identificador para preservar as respostas históricas. Novos relatórios guardam o nome, tipo e unidade dos itens para consulta mesmo após sua retirada do formulário.

Equipes → Ver gráficos abre as análises de Partidas, Pit, Individual e Geral. A falta de partidas não oculta pit ou avaliações individuais. As médias dos critérios consolidam primeiro os scouts de cada partida. Contadores, notas e pontos usam escalas separadas. Os registros detalhados FUEL/TOWER anteriores permanecem disponíveis, e avaliações rápidas não entram no cálculo antigo de contribuição estimada.

No celular, os atalhos Início, Partidas, Equipes e Análises ficam sempre visíveis; o menu Mais reúne as demais telas. Sem eventos cadastrados, a página do robô abre na avaliação individual. A análise geral mostra as avaliações disponíveis sem uma tabela de partidas vazia.

Verificação: `dotnet test FrcScout.sln` e `node --experimental-strip-types --test tests/frontend/scout-analysis.test.mjs`. O arquivo `tests/frontend/preview-api.mjs` fornece exclusivamente dados fictícios em memória para QA da interface, na porta 8088, com a API real parada; encerre-o ao terminar o teste.

O backend usa uma Clean Architecture simplificada:

- `FrcScout.Domain`: entidades, invariantes e contrato de regras de jogo;
- `FrcScout.Application`: casos de uso, validações e mecanismos de analytics;
- `FrcScout.Infrastructure`: Cosmos DB, hash de senha, JWT/refresh token e seed;
- `FrcScout.Api`: API REST, autorização por role, Swagger e health check;
- `src/frontend`: React 19, TypeScript, Vite/Vinext, Tailwind, shadcn/ui, TanStack Query, Recharts e Lucide.

O contrato `IGameRulesProvider` mantém pontuações específicas fora da interface. `GameRules2026` implementa os valores de FUEL e TOWER da temporada atual.

## Requisitos

- Docker Desktop com Docker Compose; ou
- .NET SDK 10, Node.js 22.13+ e uma instância do Cosmos DB.

## Executar com Docker

Copie as variáveis de exemplo, troque o segredo JWT e suba os três serviços:

```bash
cp .env.example .env
docker compose up --build
```

No PowerShell:

```powershell
Copy-Item .env.example .env
docker compose up --build
```

Acessos:

- interface: http://localhost:5173
- API: http://localhost:8088
- Swagger: http://localhost:8088/swagger
- health check: http://localhost:8088/health
- Cosmos Data Explorer: http://localhost:1234

O administrador inicial usa `BOOTSTRAP_ADMIN_EMAIL` e `BOOTSTRAP_ADMIN_PASSWORD`. No exemplo: `admin@frc.local` / `ChangeMe123!`. Troque a senha fora de ambientes locais.

## Cosmos DB Emulator

O Compose usa a imagem Linux vNext, API for NoSQL em gateway mode, HTTPS na porta 8081, health probe na porta 8080 e Data Explorer na porta 1234. O volume `cosmos-data` mantém os dados entre reinicializações.

O SDK .NET exige HTTPS. Durante o desenvolvimento, quando **as duas condições** `ASPNETCORE_ENVIRONMENT=Development` e `COSMOS_EMULATOR=true` estão ativas, a aplicação aceita o certificado autoassinado local. Essa exceção não é habilitada em produção.

Para confiar explicitamente no certificado, baixe `https://localhost:8081/_explorer/emulator.pem` e instale-o no repositório de certificados do sistema ou container. Nunca desabilite validação TLS em produção.

## Executar sem Docker

Configure as variáveis do `.env.example` no shell e altere `COSMOS_ENDPOINT` para o endereço do seu Cosmos. Em terminais separados:

```bash
dotnet run --project src/backend/FrcScout.Api
cd src/frontend
npm install
npm run dev
```

O preview do frontend usa a porta 3000 por padrão. `VITE_API_URL` deve apontar para o caminho `/api` da API.

## Autenticação e roles

- `ADMIN`: usuários, equipes, eventos, partidas e configurações;
- `ANALYST`: dashboards, projeções, ranking e combinações;
- `SCOUT`: partidas, pit scouting e registro de scouting.

Senhas são armazenadas com `PasswordHasher` do ASP.NET Core. Access tokens duram 15 minutos por padrão; refresh tokens aleatórios são persistidos somente como SHA-256 e rotacionados no refresh.

## API

Principais grupos: `/api/auth`, `/api/users`, `/api/teams`, `/api/team-indicators`, `/api/statbotics`, `/api/events`, `/api/matches`, `/api/scouting`, `/api/pit-scouting`, `/api/assignments`, `/api/analytics` e `/api/settings/scoring`.

As rotas administrativas `DELETE /api/events/{id}?season={ano}` e `DELETE /api/matches/{id}?eventId={evento}` executam a limpeza segura dos dados dependentes antes de remover o registro principal.

A API valida exatamente três equipes por aliança, seis equipes únicas por partida, ratings de 1 a 5, contadores não negativos e associação do robô à partida antes de salvar um ScoutReport.

## Cosmos: containers e partições

| Container | Partition key | Motivo |
| --- | --- | --- |
| Users | `/organizationId` | identidade e administração por organização |
| Teams, TeamIndicators, Events | `/season` | leituras e unicidade naturalmente sazonais |
| Matches, ScoutReports, PitScoutReports, ScoutAssignments | `/eventId` | scouting e analytics consultam um evento |
| Settings, AuditLogs | `/organizationId` | configuração e auditoria por organização |

Essa modelagem evita consultas cross-partition nos fluxos principais. Analytics é calculado no backend; o navegador não baixa todos os ScoutReports para agregar.

## Testes

```bash
dotnet test FrcScout.sln
cd src/frontend
npm run build
```

Os testes cobrem invariantes de partida, regras de 2026, consistência, score, autenticação, gerador de combinações, validação dos KPIs e complementaridade atacante/defensor. A interface diferencia dados **SCOUTED**, **ESTIMATED**, **PROJECTED**, **DEMO** e resultados oficiais futuros.
