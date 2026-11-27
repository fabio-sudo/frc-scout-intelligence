import TeamAnalyticsView from '@/components/frc/TeamAnalyticsView';

export default async function AnalyticsPage({ params }: { params: Promise<{ teamNumber: string }> }) {
  const { teamNumber } = await params;
  return <TeamAnalyticsView teamNumber={Number(teamNumber)} />;
}
