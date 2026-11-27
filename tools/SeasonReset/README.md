# Reinício local das temporadas

Utilitário exclusivo para o emulador Cosmos em `https://localhost:8081`. Usa `COSMOS_DATABASE`, `COSMOS_KEY` e `COSMOS_EMULATOR` do ambiente ou do `.env` da raiz, sem imprimir credenciais. O endereço do endpoint é fixo e a exceção de certificado aceita somente HTTPS loopback na porta 8081. Não cria nem remove banco ou containers.

Execute os comandos a partir da raiz do repositório. A inspeção é o modo padrão e não grava no banco:

```powershell
dotnet run --project tools/SeasonReset -- --inspect
```

`dotnet run --project tools/SeasonReset -- --self-test` valida em memória o escopo de exclusão, preservação de equipes, idempotência e proteções de confirmação, sem abrir conexão com o banco.

O inventário consulta os sete containers completos, entre partições, inclui registros órfãos, resume temporadas, eventos, origem, identificadores de scouts e notas, lista os eventos e imprime o SHA256 do conteúdo. `Users`, `Settings` e `AuditLogs` nunca são lidos nem alterados.

Antes de aplicar, desative o semeador antigo e pause escritores (API/importações) durante a manutenção. Revise as contagens do plano e o hash emitido pela inspeção. O hash fica inválido se qualquer documento dos sete containers mudar, incluindo seu ETag.

```powershell
dotnet run --project tools/SeasonReset -- --apply --snapshot HASH_EXATO_DA_INSPECAO --confirm-reset-local-2026-2027
```

A ferramenta cria `Backups/season-reset-UTC/`, salva e verifica os sete arquivos JSON completos, o manifesto com hashes e o plano com IDs/partições/ETags antes da primeira alteração. Consulta novamente o banco após o backup e recusa alterações se o snapshot mudou. Cada exclusão exige o ETag original; uma alteração concorrente interrompe a execução.

O plano preserva equipes por número. Copia equipes anteriores a 2026 que faltarem em 2026 e a união de todos os números para 2027; nunca sobrescreve equipes existentes. Remove marcadores/notas fictícias das novas cópias. Apenas depois de verificar a presença dos números nas temporadas de destino remove equipes anteriores a 2026. Demais temporadas futuras existentes permanecem.

Esvazia `TeamIndicators`, `Matches`, `ScoutReports` e `ScoutAssignments`. Remove eventos anteriores a 2026 ou com prova explícita de demo e apenas pits com marcadores textuais explícitos de demo. Os marcadores são a palavra inteira `demo` e expressões `dados fictícios`, `estatísticas fictícias` e `evento fictício`, sem distinção de maiúsculas. IDs/eventos/scouts associados a demo não bastam, por si só, para excluir um pit. Um pit preservado pode ficar órfão se seu evento antigo for removido; o inventário sinaliza esse caso. Eventos sem temporada reconhecida ficam preservados, salvo marcador demo.

A execução é idempotente: nova inspeção após conclusão deve planejar zero cópias/exclusões. Se uma execução falhar parcialmente, preserve seu backup e faça nova inspeção antes de repetir com o novo hash. O manifesto `completed.json` só existe após verificação final bem-sucedida.

## Recuperação preservando alterações posteriores

Pause os escritores e inspecione para obter o hash atual. A recuperação verifica todos os hashes do backup original, faz outro backup completo do estado atual e recria apenas documentos ausentes. Não sobrescreve alterações posteriores nem remove documentos novos.

```powershell
dotnet run --project tools/SeasonReset -- --restore --backup Backups/season-reset-UTC --snapshot HASH_ATUAL --confirm-restore-missing-local
dotnet run --project tools/SeasonReset -- --inspect
```

As cópias de equipes em 2026/2027 permanecem após essa recuperação aditiva. `created-teams.json` no backup original lista os IDs, partições e ETags de cada cópia criada, para uma eventual reversão exata supervisionada. Os metadados internos `_rid`, `_self`, `_etag`, `_attachments` e `_ts` são recriados pelo Cosmos na recuperação; o conteúdo de negócio é preservado. Guarde os backups como dados locais do projeto; não publique os JSONs.
