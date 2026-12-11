import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { FileDown, FileSpreadsheet } from 'lucide-react'
import { useState } from 'react'
import { departmentAvailabilityApi, type AvailabilityTerm } from '../../api/appointments'
import type { DepartmentAvailability } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { PageHeader } from '../../components/PageHeader'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { dayOfWeekLabels, formatTime, workDays } from '../../lib/appointments'
import { formatMinutes, termFromValue, termOptionLabel, termValue } from '../../lib/availabilityTerms'
import { saveBlob } from '../../lib/documents'
import { advisorFullName } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './DepartmentAvailability.module.css'

function seasonSlug(data: DepartmentAvailability): string {
  return data.season === 'Fall' ? 'guz' : 'bahar'
}

/**
 * Bölüm başkanına döneme göre danışman görüşme saatleri (8.5), salt okunur. Dönem seçilir; tablo bölümün aktif
 * danışmanlarını ve haftalık saatlerini gösterir, aynı tablo Excel ya da PDF olarak indirilir (indirme kayda geçer).
 * Saatleri danışmanlar kendi "Müsait saatlerim" pencerelerinden girer.
 */
export function DepartmentAvailabilityPage() {
  const [term, setTerm] = useState<AvailabilityTerm | undefined>(undefined)
  const query = useQuery({
    queryKey: ['department-availability', term ? termValue(term) : 'current'],
    queryFn: () => departmentAvailabilityApi.get(term),
    placeholderData: keepPreviousData,
  })
  const data = query.data
  const download = useMutation({
    mutationFn: async (format: 'xlsx' | 'pdf') => {
      const selected = { academicYear: data!.academicYear, season: data!.season }
      const blob = await departmentAvailabilityApi.export(format, selected)
      saveBlob(blob, `gorusme-saatleri-${data!.academicYear}-${seasonSlug(data!)}.${format}`)
    },
  })

  const missing = data ? data.advisors.filter((a) => a.windows.length === 0).length : 0
  const description = data ? `${data.departmentName} · ${data.termLabel} · ${data.advisors.length} danışman` : undefined

  return (
    <>
      <PageHeader title="Görüşme saatleri" description={description} />

      {query.isError ? (
        <Alert>{errorText(query.error, 'Görüşme saatleri yüklenemedi.')}</Alert>
      ) : !data ? (
        <Spinner label="Görüşme saatleri yükleniyor" />
      ) : (
        <>
          <section className={styles.toolbar} aria-label="Dönem ve çıktı">
            <Select
              label="Dönem"
              options={data.terms.map((t) => ({ value: termValue(t), label: termOptionLabel(t, data.terms, false) }))}
              value={termValue(data)}
              disabled={query.isFetching}
              onChange={(e) => setTerm(termFromValue(e.target.value, data.terms))}
            />
            <div className={styles.actions}>
              <Button
                variant="secondary"
                loading={download.isPending && download.variables === 'xlsx'}
                disabled={download.isPending}
                onClick={() => download.mutate('xlsx')}
              >
                <FileSpreadsheet size={16} aria-hidden="true" /> Excel'e aktar
              </Button>
              <Button
                variant="secondary"
                loading={download.isPending && download.variables === 'pdf'}
                disabled={download.isPending}
                onClick={() => download.mutate('pdf')}
              >
                <FileDown size={16} aria-hidden="true" /> PDF indir
              </Button>
            </div>
          </section>

          {download.isError ? (
            <div className={styles.notice}>
              <Alert>{errorText(download.error, 'Dosya oluşturulamadı.')}</Alert>
            </div>
          ) : null}
          {missing > 0 ? (
            <div className={styles.notice}>
              <Alert>
                {missing} danışman {data.termLabel} dönemi için görüşme saati girmemiş; öğrencileri bu dönemin tarihlerine
                randevu talep edemez.
              </Alert>
            </div>
          ) : null}

          <div className={styles.tableCard}>
            {data.advisors.length === 0 ? (
              <p className={styles.empty}>Bölümde aktif danışman yok.</p>
            ) : (
              <div className={tableStyles.scroll}>
                <table className={tableStyles.table}>
                  <caption className="visually-hidden">
                    {data.termLabel} danışman görüşme saatleri
                  </caption>
                  <thead>
                    <tr>
                      <th scope="col">Danışman</th>
                      {workDays.map((day) => (
                        <th key={day} scope="col">
                          {dayOfWeekLabels[day]}
                        </th>
                      ))}
                      <th scope="col">Haftalık</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.advisors.map((advisor) => (
                      <tr key={advisor.advisorId}>
                        <th scope="row" className={styles.advisorName}>
                          {advisorFullName(advisor)}
                          <span className={styles.email}>{advisor.email}</span>
                        </th>
                        {workDays.map((day) => {
                          const ranges = advisor.windows.filter((w) => w.dayOfWeek === day)
                          return (
                            <td key={day}>
                              {ranges.length === 0 ? (
                                <span className={styles.none} aria-label="Saat yok">
                                  —
                                </span>
                              ) : (
                                <ul className={styles.ranges}>
                                  {ranges.map((w) => (
                                    <li key={w.startTime}>
                                      {formatTime(w.startTime)}–{formatTime(w.endTime)}
                                    </li>
                                  ))}
                                </ul>
                              )}
                            </td>
                          )
                        })}
                        <td className={tableStyles.numeric}>
                          {advisor.windows.length === 0 ? <Badge tone="warning">Girilmedi</Badge> : formatMinutes(advisor.weeklyMinutes)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}
    </>
  )
}
