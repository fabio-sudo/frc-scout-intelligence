'use client';

import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useEffect, useState } from 'react';

declare global {
  interface Document {
    modelContext?: {
      registerTool: (tool: {
        name: string;
        title?: string;
        description: string;
        inputSchema: object;
        execute: (input: unknown) => unknown;
        annotations?: { readOnlyHint?: boolean; untrustedContentHint?: boolean };
      }, options?: { signal?: AbortSignal }) => void | Promise<void>;
    };
  }
}

export default function Providers({ children }: { children: React.ReactNode }) {
  const [queryClient] = useState(() => new QueryClient({ defaultOptions: { queries: { staleTime: 30_000, retry: 1 } } }));

  useEffect(() => {
    const context = document.modelContext;
    if (!context?.registerTool) return;
    const lifecycle = new AbortController();
    void Promise.resolve(context.registerTool({
      name: 'open_scout_mode',
      title: 'Abrir modo Scout',
      description: 'Abre o formulário rápido para observar uma equipe em uma partida.',
      inputSchema: {
        type: 'object',
        properties: { matchId: { type: 'string' }, teamId: { type: 'string' }, eventId: { type: 'string' } },
        required: ['matchId', 'teamId', 'eventId'],
        additionalProperties: false,
      },
      annotations: { readOnlyHint: true, untrustedContentHint: false },
      execute(input) {
        const value = input as { matchId?: string; teamId?: string; eventId?: string };
        if (!value.matchId || !value.teamId || !value.eventId) throw new Error('matchId, teamId e eventId são obrigatórios.');
        window.location.href = `/scouting/match/${encodeURIComponent(value.matchId)}/${encodeURIComponent(value.teamId)}?eventId=${encodeURIComponent(value.eventId)}`;
        return { status: 'navigating', matchId: value.matchId, teamId: value.teamId };
      },
    }, { signal: lifecycle.signal })).catch(() => undefined);
    return () => lifecycle.abort();
  }, []);

  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>;
}
