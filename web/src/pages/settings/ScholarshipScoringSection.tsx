import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { scholarshipScoringApi } from '../../api/scholarshipScoring'
import type { ScholarshipScoringConfig, ScholarshipScoringSettingsResponse } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Spinner } from '../../components/Spinner'
import { TextField } from '../../components/TextField'
import { formatDateTime } from '../../lib/format'
import { parseAmount } from '../../lib/infoForm'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './SettingsPage.module.css'

type Key = keyof ScholarshipScoringConfig
type Kind = 'int' | 'money' | 'gpa'
interface Field {
  key: Key
  label: string
  kind?: Kind
  hint?: string
}

/**
 * Ayar alanları, formdaki kategorilere göre gruplu. Ekran bu listeden çizilir; yeni bir ayar eklemek için yalnızca
 * buraya bir satır eklenir. Anlamları sunucudaki ScholarshipScoringConfig'te.
 */
const groups: { title: string; note?: string; fields: Field[] }[] = [
  {
    title: 'Genel',
    fields: [
      { key: 'netMinimumWage', label: 'Net asgari ücret (TL)', kind: 'money', hint: 'Girilmezse kişi başı gelir ve toplam puan hesaplanmaz.' },
      { key: 'needThreshold', label: 'Yemek bursu eşiği', hint: 'Toplam puanı bu değerin üstünde olan öğrenci "ihtiyacı var" işaretlenir.' },
      { key: 'priorityBonus', label: 'Öncelikli grup ek puanı', hint: 'Şehit/gazi yakını, devlet koruması, %40+ engelli, milli sporcu, afetzede. Toplam 100\'de kesilir.' },
    ],
  },
  {
    title: 'A. Kişi başı gelir',
    note: 'Kişi başı gelir = hane geliri ÷ hane kişi sayısı; net asgari ücrete oranlanır.',
    fields: [
      { key: 'incomeBand1Percent', label: '1. dilim: %… altı' },
      { key: 'incomeBand1Points', label: '1. dilim puanı' },
      { key: 'incomeBand2Percent', label: '2. dilim: %… ve altı' },
      { key: 'incomeBand2Points', label: '2. dilim puanı' },
      { key: 'incomeBand3Percent', label: '3. dilim: %… ve altı' },
      { key: 'incomeBand3Points', label: '3. dilim puanı' },
      { key: 'incomeBand4Percent', label: '4. dilim: %… ve altı' },
      { key: 'incomeBand4Points', label: '4. dilim puanı' },
      { key: 'incomeAbovePoints', label: 'Son dilimin üstü puanı' },
      { key: 'incomeMax', label: 'Kategori üst sınırı' },
    ],
  },
  {
    title: 'B. Aile ve sosyal durum',
    note: 'Koşullar toplanır ve üst sınırda kesilir.',
    fields: [
      { key: 'bothParentsDeceasedPoints', label: 'İkisi de vefat / devlet korumasında büyümüş' },
      { key: 'oneParentDeceasedPoints', label: 'Anne veya babadan biri vefat' },
      { key: 'parentsSeparatedPoints', label: 'Anne-baba boşanmış / ayrı' },
      { key: 'disabledFamilyMemberPoints', label: 'Ailede %40+ engelli / bakıma muhtaç birey' },
      { key: 'familyMax', label: 'Kategori üst sınırı' },
    ],
  },
  {
    title: 'C. Barınma',
    note: 'Ailenin ve öğrencinin barınması toplanır ve üst sınırda kesilir.',
    fields: [
      { key: 'familyRentPoints', label: 'Ailesi kirada' },
      { key: 'privateHousingPoints', label: 'Özel yurt / öğrenci evi' },
      { key: 'kykDormitoryPoints', label: 'KYK yurdu' },
      { key: 'withFamilyPoints', label: 'Ailesinin yanında' },
      { key: 'housingMax', label: 'Kategori üst sınırı' },
    ],
  },
  {
    title: 'D. Okuyan kardeş',
    fields: [
      { key: 'universitySiblingPoints', label: 'Üniversitedeki her kardeş' },
      { key: 'universitySiblingMax', label: 'Üniversitedeki kardeş üst sınırı' },
      { key: 'schoolSiblingPoints', label: 'Lise / ilköğretimdeki her kardeş' },
      { key: 'schoolSiblingMax', label: 'Lise / ilköğretim üst sınırı' },
      { key: 'siblingsMax', label: 'Kategori üst sınırı' },
    ],
  },
  {
    title: 'E. Öğrencinin geliri ve bursu',
    note: 'Birden fazla koşul tutuyorsa en düşük puan alınır.',
    fields: [
      { key: 'noIncomePoints', label: 'Burs almıyor ve çalışmıyor' },
      { key: 'loanOnlyPoints', label: 'Yalnızca geri ödemeli kredi' },
      { key: 'partTimePoints', label: 'Yarı zamanlı çalışıyor' },
      { key: 'grantPoints', label: 'Karşılıksız burs alıyor' },
      { key: 'fullTimePoints', label: 'Sigortalı tam zamanlı çalışıyor' },
      { key: 'incomeStatusMax', label: 'Kategori üst sınırı' },
    ],
  },
  {
    title: 'F. GANO',
    note: '1. sınıf öğrencileri en yüksek dilimin puanını alır.',
    fields: [
      { key: 'gpaHighMin', label: 'Yüksek dilim: GANO en az', kind: 'gpa' },
      { key: 'gpaHighPoints', label: 'Yüksek dilim puanı' },
      { key: 'gpaMidMin', label: 'Orta dilim: GANO en az', kind: 'gpa' },
      { key: 'gpaMidPoints', label: 'Orta dilim puanı' },
      { key: 'gpaLowMin', label: 'Alt dilim: GANO en az', kind: 'gpa' },
      { key: 'gpaLowPoints', label: 'Alt dilim puanı' },
      { key: 'gpaMax', label: 'Kategori üst sınırı' },
    ],
  },
  {
    title: 'Ön eleme uyarıları',
    note: 'Disiplin cezası ve süre aşımı OBİS\'ten gelir. Uyarılar öğrenciyi elemez, yalnızca gösterilir.',
    fields: [
      { key: 'realEstateWarningCount', label: 'Gayrimenkul sayısı (oturulan ev dahil) en az' },
      { key: 'vehicleWarningCount', label: 'Araç sayısı en az' },
    ],
  },
]

const allFields = groups.flatMap((g) => g.fields)
type Draft = Record<Key, string>

function toDraft(settings: ScholarshipScoringConfig): Draft {
  return Object.fromEntries(
    allFields.map((f) => {
      const value = settings[f.key]
      if (value === null || value === undefined) return [f.key, '']
      if (f.kind === 'money') return [f.key, String(value).replace('.', ',')]
      if (f.kind === 'gpa') return [f.key, Number(value).toFixed(2)]
      return [f.key, String(value)]
    }),
  ) as Draft
}

/** Taslak → ayar; geçersiz sayılar alan hatası olarak döner. */
function toSettings(draft: Draft): { settings: ScholarshipScoringConfig; errors: Record<string, string> } {
  const errors: Record<string, string> = {}
  const settings: Record<string, number | null> = {}
  for (const f of allFields) {
    const text = draft[f.key].trim()
    if (f.kind === 'money') {
      const amount = text === '' ? null : parseAmount(text)
      if (amount !== null && (Number.isNaN(amount) || amount <= 0)) errors[f.key] = 'Geçerli bir tutar girin (ör. 22.104,67).'
      settings[f.key] = amount
    } else if (f.kind === 'gpa') {
      const gpa = Number(text.replace(',', '.'))
      if (text === '' || Number.isNaN(gpa)) errors[f.key] = '0 ile 4 arasında bir değer girin (ör. 2.50).'
      settings[f.key] = gpa
    } else {
      if (!/^\d+$/.test(text)) errors[f.key] = 'Tam sayı girin.'
      settings[f.key] = Number(text)
    }
  }
  return { settings: settings as unknown as ScholarshipScoringConfig, errors }
}

/**
 * Burs puanlaması ayarları (5.7, hocanın maddesi: her değer kod değiştirmeden güncellenebilir). Bölüm başkanı
 * kendi bölümü için düzenler; puanlar saklanmadığı için kaydedince tüm öğrencilerin puanı yeni ayarlarla hesaplanır.
 */
export function ScholarshipScoringSection() {
  const query = useQuery({ queryKey: ['settings', 'scholarship-scoring'], queryFn: scholarshipScoringApi.settings })
  // Kayıttan sonra form yeni değerlerle yeniden kurulur; "kaydedildi" mesajı kaybolmasın diye burada tutulur
  const [saved, setSaved] = useState(false)
  return (
    <Card title="Burs puanlaması">
      {query.isError ? (
        <Alert>{errorText(query.error, 'Burs puanlama ayarları yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Burs puanlama ayarları yükleniyor" />
      ) : (
        <ScoringForm key={query.data.updatedAt ?? 'default'} response={query.data} saved={saved} setSaved={setSaved} />
      )}
    </Card>
  )
}

function ScoringForm({
  response,
  saved,
  setSaved,
}: {
  response: ScholarshipScoringSettingsResponse
  saved: boolean
  setSaved: (value: boolean) => void
}) {
  const queryClient = useQueryClient()
  const [draft, setDraft] = useState<Draft>(() => toDraft(response.settings))
  const [errors, setErrors] = useState<Record<string, string>>({})

  const mutation = useMutation({
    mutationFn: (settings: ScholarshipScoringConfig) => scholarshipScoringApi.updateSettings(settings),
    onSuccess: (data) => {
      setSaved(true)
      queryClient.setQueryData(['settings', 'scholarship-scoring'], data)
      // Öğrenci detaylarındaki puanlar yeni ayarlarla yeniden istensin
      void queryClient.invalidateQueries({ queryKey: ['scholarship-score'] })
    },
    onError: (error) => {
      if (error instanceof ApiError && error.fieldErrors) setErrors(error.fieldErrors)
    },
  })

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const { settings, errors: found } = toSettings(draft)
    setErrors(found)
    setSaved(false)
    if (Object.keys(found).length === 0) mutation.mutate(settings)
  }

  return (
    <form className={styles.form} onSubmit={submit} noValidate aria-label="Burs puanlama ayarları">
      <p className={styles.muted}>
        {response.updatedAt
          ? `Son güncelleme: ${formatDateTime(response.updatedAt)}`
          : 'Bölümünüz için henüz ayar kaydedilmedi; hocanın değerlendirme formundaki varsayılan değerler geçerli.'}
      </p>
      {response.settings.netMinimumWage === null ? (
        <Alert>Net asgari ücret girilmedi; öğrencilerin burs puanı hesaplanamıyor.</Alert>
      ) : null}
      {Object.keys(errors).length > 0 ? <Alert>Ayarlarda düzeltilmesi gereken {Object.keys(errors).length} alan var.</Alert> : null}
      {mutation.isError && !(mutation.error instanceof ApiError && mutation.error.fieldErrors) ? (
        <Alert>{errorText(mutation.error, 'Ayarlar kaydedilemedi.')}</Alert>
      ) : null}
      {saved ? <Alert variant="info">Burs puanlama ayarları kaydedildi. Puanlar yeni ayarlarla hesaplanır.</Alert> : null}

      {groups.map((group) => (
        <fieldset key={group.title} className={styles.group}>
          <legend className={styles.legend}>{group.title}</legend>
          {group.note ? <p className={styles.muted}>{group.note}</p> : null}
          <div className={styles.fields}>
            {group.fields.map((f) => (
              <TextField
                key={f.key}
                label={f.label}
                inputMode={f.kind === 'int' || !f.kind ? 'numeric' : 'decimal'}
                value={draft[f.key]}
                onChange={(e) => {
                  setSaved(false)
                  setDraft((current) => ({ ...current, [f.key]: e.target.value }))
                }}
                error={errors[f.key]}
                hint={f.hint}
              />
            ))}
          </div>
        </fieldset>
      ))}

      <div className={styles.actions}>
        <Button type="submit" loading={mutation.isPending}>
          Burs ayarlarını kaydet
        </Button>
      </div>
    </form>
  )
}
