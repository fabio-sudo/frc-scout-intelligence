import ScoutMode from '@/components/frc/QuickScoutMode';

export default async function ScoutPage({ params, searchParams }: { params: Promise<{ matchId: string; teamId: string }>; searchParams: Promise<{ eventId?: string }> }) {
  const { matchId, teamId } = await params;
  const query = await searchParams;
  return <ScoutMode matchId={matchId} teamId={teamId} eventId={query.eventId ?? ''} />;
}
