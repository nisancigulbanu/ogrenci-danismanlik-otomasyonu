import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { alertsApi } from '../../api/alerts'
import { ApiError } from '../../api/client'
import type { AlertSettings, AlertSettingsUpdateResult } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Spinner } from '../../components/Spinner'
import { TextField } from '../../components/TextField'
import { formatDateTime } from '../../lib/format'
import { CurriculumSection } from './CurriculumSection'
import { ScholarshipScoringSection } from './ScholarshipScoringSection'
import styles from './SettingsPage.module.css'

// Sunucudaki AlertRules ile aynı sınırlar (asıl kontrol sunucudadır)
const MAX_GPA = 4
const MAX_MARGIN = 10
const MIN_REPEAT = 2
const MAX_REPEAT = 10
const MAX_MISSING = 20

interface FormState {
  gpaThreshold: string
  absenceMarginWeeks: string
  repeatAttemptThreshold: string
  missingCourseThreshold: string
}

type FieldErrors = Partial<Record<keyof FormState, string>>

function toForm(settings: AlertSettings): FormState {
  return {
    gpaThreshold: settings.gpaThreshold.toFixed(2),
    absenceMarginWeeks: String(settings.absenceMarginWeeks),
    repeatAttemptThreshold: String(settings.repeatAttemptThreshold),
    missingCourseThreshold: String(settings.missingCourseThreshold),
  }
}

/** İstemci tarafı ön kontrol; aynı kurallar sunucuda da uygulanır. */
function validate(form: FormState): FieldErrors {
  const errors: FieldErrors = {}
  const gpa = Number(form.gpaThreshold)
  if (!form.gpaThreshold || Number.isNaN(gpa) || gpa <= 0 || gpa > MAX_GPA || !/^\d+(\.\d{1,2})?$/.test(form.gpaThreshold)) {
    errors.gpaThreshold = `0.01 ile ${MAX_GPA.toFixed(2)} arasında, en fazla iki ondalıklı bir değer girin.`
  }
  const margin = Number(form.absenceMarginWeeks)
  if (!/^\d+$/.test(form.absenceMarginWeeks) || margin > MAX_MARGIN) {
    errors.absenceMarginWeeks = `0 ile ${MAX_MARGIN} arasında tam sayı girin.`
  }
  const repeat = Number(form.repeatAttemptThreshold)
  if (!/^\d+$/.test(form.repeatAttemptThreshold) || repeat < MIN_REPEAT || repeat > MAX_REPEAT) {
    errors.repeatAttemptThreshold = `${MIN_REPEAT} ile ${MAX_REPEAT} arasında tam sayı girin.`
  }
  const missing = Number(form.missingCourseThreshold)
  if (!/^\d+$/.test(form.missingCourseThreshold) || missing < 1 || missing > MAX_MISSING) {
    errors.missingCourseThreshold = `1 ile ${MAX_MISSING} arasında tam sayı girin.`
  }
  return errors
}

function resultMessage(result: AlertSettingsUpdateResult): string {
  const { created, reopened, resolved } = result.evaluation
  return `Eşikler kaydedildi. Uyarılar yeniden değerlendirildi: ${created + reopened} yeni, ${resolved} kapandı.`
}

/**
 * Bölüm yetkilisinin ayarlar sayfası (rapor Bölüm 4: uyarı eşiklerini ve müfredatı ayarlar).
 * Eşikler kaydedilince bölümün uyarıları sunucuda hemen yeniden değerlendirilir. Müfredat: CurriculumSection.
 */
export function SettingsPage() {
  const query = useQuery({ queryKey: ['settings', 'alerts'], queryFn: alertsApi.settings })

  return (
    <>
      <PageHeader title="Müfredat ve ayarlar" description="Bölümünüzün uyarı eşikleri, burs puanlaması ve müfredatı" />
      <div className={styles.layout}>
        <Card title="Uyarı eşikleri">
          {query.isError ? (
            <Alert>{query.error instanceof ApiError ? query.error.message : 'Ayarlar yüklenemedi.'}</Alert>
          ) : query.isPending ? (
            <Spinner label="Ayarlar yükleniyor" />
          ) : (
            <AlertSettingsForm settings={query.data} />
          )}
        </Card>
        <ScholarshipScoringSection />
        <CurriculumSection />
      </div>
    </>
  )
}

function AlertSettingsForm({ settings }: { settings: AlertSettings }) {
  const queryClient = useQueryClient()
  const [form, setForm] = useState<FormState>(() => toForm(settings))
  const [errors, setErrors] = useState<FieldErrors>({})
  const [message, setMessage] = useState<string | null>(null)

  const mutation = useMutation({
    mutationFn: () =>
      alertsApi.updateSettings({
        gpaThreshold: Number(form.gpaThreshold),
        absenceMarginWeeks: Number(form.absenceMarginWeeks),
        repeatAttemptThreshold: Number(form.repeatAttemptThreshold),
        missingCourseThreshold: Number(form.missingCourseThreshold),
      }),
    onSuccess: (result) => {
      setMessage(resultMessage(result))
      queryClient.setQueryData(['settings', 'alerts'], result.settings)
    },
  })

  const update = (key: keyof FormState, value: string) => {
    setMessage(null)
    setForm((current) => ({ ...current, [key]: value }))
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const found = validate(form)
    setErrors(found)
    if (Object.keys(found).length === 0) {
      mutation.mutate()
    }
  }

  return (
    <form className={styles.form} onSubmit={submit} noValidate>
      <p className={styles.muted}>
        {settings.isDefault
          ? 'Bölümünüz için henüz ayar kaydedilmedi; varsayılan değerler geçerli.'
          : `Son güncelleme: ${formatDateTime(settings.updatedAt!)}`}
      </p>
      {mutation.isError ? (
        <Alert>{mutation.error instanceof ApiError ? mutation.error.message : 'Ayarlar kaydedilemedi. Lütfen tekrar deneyin.'}</Alert>
      ) : null}
      {message ? <Alert variant="info">{message}</Alert> : null}

      <div className={styles.fields}>
        <TextField
          label="GANO eşiği"
          inputMode="decimal"
          value={form.gpaThreshold}
          onChange={(e) => update('gpaThreshold', e.target.value)}
          error={errors.gpaThreshold}
          hint="GANO'su bu değerin altında olan öğrenciler için uyarı oluşturulur."
        />
        <TextField
          label="Devamsızlık uyarı aralığı (hafta)"
          inputMode="numeric"
          value={form.absenceMarginWeeks}
          onChange={(e) => update('absenceMarginWeeks', e.target.value)}
          error={errors.absenceMarginWeeks}
          hint="Bir derste devamsızlık sınırına bu kadar hafta veya daha az kalınca uyarı oluşturulur."
        />
        <TextField
          label="Ders tekrarı eşiği (kaçıncı alış)"
          inputMode="numeric"
          value={form.repeatAttemptThreshold}
          onChange={(e) => update('repeatAttemptThreshold', e.target.value)}
          error={errors.repeatAttemptThreshold}
          hint="Ders bu kadar kez veya daha fazla alınıyorsa uyarı oluşturulur (3 = ikinci tekrar)."
        />
        <TextField
          label="Eksik ders eşiği"
          inputMode="numeric"
          value={form.missingCourseThreshold}
          onChange={(e) => update('missingCourseThreshold', e.target.value)}
          error={errors.missingCourseThreshold}
          hint="Yarıyılı geçmiş, bu dönem açılmış ama alınmayan zorunlu ders sayısı buna ulaşınca uyarı oluşturulur (yaz dönemi hariç)."
        />
      </div>

      <div className={styles.actions}>
        <Button type="submit" loading={mutation.isPending}>
          Kaydet
        </Button>
      </div>
    </form>
  )
}
