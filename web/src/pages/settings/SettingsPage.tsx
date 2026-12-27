import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { departmentSettingsApi } from '../../api/departmentSettings'
import type { DepartmentSettings, DepartmentSettingsUpdateResult } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Spinner } from '../../components/Spinner'
import { TextField } from '../../components/TextField'
import { formatDateTime } from '../../lib/format'
import { ScholarshipScoringSection } from './ScholarshipScoringSection'
import styles from './SettingsPage.module.css'

// Sunucudaki DepartmentSettingsRules ile aynı sınırlar (asıl kontrol sunucudadır)
const MAX_GPA = 4
const MAX_GRADUATION_ECTS = 400

interface FormState {
  gpaThreshold: string
  graduationEcts: string
}

type FieldErrors = Partial<Record<keyof FormState, string>>

function toForm(settings: DepartmentSettings): FormState {
  return {
    gpaThreshold: settings.gpaThreshold.toFixed(2),
    graduationEcts: String(settings.graduationEcts),
  }
}

/** Türkçe klavyede ondalık virgülle yazılır; "2,50" ile "2.50" aynıdır. */
function normalizeGpa(text: string): string {
  return text.trim().replace(',', '.')
}

/** İstemci tarafı ön kontrol; aynı kurallar sunucuda da uygulanır. */
function validate(form: FormState): FieldErrors {
  const errors: FieldErrors = {}
  const gpaText = normalizeGpa(form.gpaThreshold)
  const gpa = Number(gpaText)
  if (!gpaText || Number.isNaN(gpa) || gpa <= 0 || gpa > MAX_GPA || !/^\d+(\.\d{1,2})?$/.test(gpaText)) {
    errors.gpaThreshold = `0.01 ile ${MAX_GPA.toFixed(2)} arasında, en fazla iki ondalıklı bir değer girin.`
  }
  const ects = Number(form.graduationEcts)
  if (!/^\d+$/.test(form.graduationEcts) || ects < 1 || ects > MAX_GRADUATION_ECTS) {
    errors.graduationEcts = `1 ile ${MAX_GRADUATION_ECTS} arasında tam sayı girin.`
  }
  return errors
}

function resultMessage(result: DepartmentSettingsUpdateResult): string {
  const { created, reopened, resolved } = result.evaluation
  return `Ayarlar kaydedildi. Uyarılar yeniden değerlendirildi: ${created + reopened} yeni, ${resolved} kapandı.`
}

/**
 * Bölüm yetkilisinin ayarlar sayfası (rapor Bölüm 4). GANO eşiği kaydedilince bölümün uyarıları sunucuda hemen
 * yeniden değerlendirilir. Ders ve müfredat ekranları kapsam dışıdır (5.9).
 */
export function SettingsPage() {
  const query = useQuery({ queryKey: ['settings', 'department'], queryFn: departmentSettingsApi.get })

  return (
    <>
      <PageHeader title="Bölüm ayarları" description="Bölümünüzün GANO uyarı eşiği, mezuniyet AKTS'si ve burs puanlaması" />
      <div className={styles.layout}>
        <Card title="Uyarı ve mezuniyet">
          {query.isError ? (
            <Alert>{query.error instanceof ApiError ? query.error.message : 'Ayarlar yüklenemedi.'}</Alert>
          ) : query.isPending ? (
            <Spinner label="Ayarlar yükleniyor" />
          ) : (
            <DepartmentSettingsForm settings={query.data} />
          )}
        </Card>
        <ScholarshipScoringSection />
      </div>
    </>
  )
}

function DepartmentSettingsForm({ settings }: { settings: DepartmentSettings }) {
  const queryClient = useQueryClient()
  const [form, setForm] = useState<FormState>(() => toForm(settings))
  const [errors, setErrors] = useState<FieldErrors>({})
  const [message, setMessage] = useState<string | null>(null)

  const mutation = useMutation({
    mutationFn: () =>
      departmentSettingsApi.update({
        gpaThreshold: Number(normalizeGpa(form.gpaThreshold)),
        graduationEcts: Number(form.graduationEcts),
      }),
    onSuccess: (result) => {
      setMessage(resultMessage(result))
      queryClient.setQueryData(['settings', 'department'], result.settings)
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
          label="Mezuniyet AKTS'si"
          inputMode="numeric"
          value={form.graduationEcts}
          onChange={(e) => update('graduationEcts', e.target.value)}
          error={errors.graduationEcts}
          hint="Mezuniyet için gereken toplam AKTS; öğrencinin AKTS'si bu değere göre gösterilir (ör. 182 / 240)."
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
