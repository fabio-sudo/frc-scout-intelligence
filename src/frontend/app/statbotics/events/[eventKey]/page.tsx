import StatboticsEventView from '@/components/frc/StatboticsEventView';

export default async function StatboticsEventPage({ params }: { params: Promise<{ eventKey: string }> }) {
  const { eventKey } = await params;
  return <StatboticsEventView eventKey={eventKey} />;
}
