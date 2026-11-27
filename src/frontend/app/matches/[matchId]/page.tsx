import MatchBriefing from '@/components/frc/MatchBriefing';

export default async function MatchPage({
  params,
  searchParams,
}: {
  params: Promise<{ matchId: string }>;
  searchParams: Promise<{ eventId?: string }>;
}) {
  const { matchId } = await params;
  const query = await searchParams;
  return <MatchBriefing matchId={matchId} eventId={query.eventId ?? 'demo-event-2026'} />;
}
