import { useQuery } from '@tanstack/react-query'
import { advisorAssignmentsApi } from '../../api/advisorAssignments'

/** Atama geçmişi sorgusu; atama ekranındaki diyalog ve öğrenci detayındaki kart aynı önbelleği paylaşır. */
export function useAssignmentHistory(studentId: number) {
  return useQuery({
    queryKey: ['advisor-assignments', 'history', studentId],
    queryFn: () => advisorAssignmentsApi.history(studentId),
  })
}
