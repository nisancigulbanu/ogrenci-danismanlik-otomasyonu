import { Card } from '../../components/Card'
import { AssignmentHistoryContent } from '../assignments/AssignmentHistoryDialog'
import { useAssignmentHistory } from '../assignments/useAssignmentHistory'

/**
 * Öğrenci detayında danışman geçmişi: hangi danışman hangi tarihler arasında (aktif atama en üstte).
 * Danışman kendi aktif öğrencisi için, bölüm başkanı bölümündeki her öğrenci için görür (yetki sunucuda).
 */
export function AdvisorHistoryCard({ studentId }: { studentId: number }) {
  const query = useAssignmentHistory(studentId)
  return (
    <Card title="Danışman geçmişi">
      <AssignmentHistoryContent query={query} />
    </Card>
  )
}
