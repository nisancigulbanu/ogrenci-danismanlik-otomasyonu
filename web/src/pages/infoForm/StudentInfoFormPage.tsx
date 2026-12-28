import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent, type ReactNode } from 'react'
import { ApiError } from '../../api/client'
import { infoFormsApi } from '../../api/infoForms'
import type { CountryItem, InfoFormResponse, ProvinceItem } from '../../api/types'
import { Alert } from '../../components/Alert'
import { KvkkNote } from '../../components/KvkkNote'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Checkbox } from '../../components/Checkbox'
import { PageHeader } from '../../components/PageHeader'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import { TextArea } from '../../components/TextArea'
import { TextField } from '../../components/TextField'
import { YesNoField } from '../../components/YesNoField'
import { formatDateTimeWithYear } from '../../lib/format'
import {
  bloodTypeLabels,
  educationLevelLabels,
  familyHomeLabels,
  housingLabels,
  infoFormStatusLabels,
  infoFormSteps,
  optionsOf,
  parentsRelationshipLabels,
  stepOfKey,
  studentEmploymentLabels,
  summaryStep,
  toDraft,
  toRequest,
  turkeyCode,
  validateFormat,
  validateSubmit,
  type InfoFormDraft,
  type ParentDraft,
} from '../../lib/infoForm'
import { errorText } from '../appointments/useAppointmentMutation'
import { FormProgressBar, FormStatusBadge, MissingList } from './FormProgress'
import styles from './InfoForm.module.css'
import { InfoFormPdfButton } from './InfoFormPdfButton'
import { StudentPhotoCard } from './PhotoCard'
import { ScholarshipsEditor } from './ScholarshipsEditor'

type Message = 'draft' | 'submitted' | null

/**
 * Öğrenci bilgi formu, adım adım (8.2). İçerik fakültenin basılı "Öğrenci Bilgi Formu" (TF-ÖİŞL-13) ile aynıdır (6.1);
 * PDF çıktısı o düzende. Ad, öğrenci no, bölüm, öğretim türü ve GANO OBİS'ten gelir, burada sorulmaz.
 * Adımlar: 1 kimlik ve iletişim, 2 adres/sağlık/özel durumlar, 3 anne-baba, 4 aile ve ekonomik durum, 5 burs değerlendirme,
 * 6 özet ve gönder. Taslakta her "Kaydet ve devam et" formu taslak olarak kaydeder (boş alan serbest); hangi alanların
 * zorunlu olduğu ve doluluk yüzdesi sunucudan gelir. "Formu gönder" yalnızca %100'de açılır.
 * Gönderilmiş form taslağa düşmez: adımlar arasında kaydetmeden geçilir, değişiklikler son adımda gönderilir.
 * Burs satırları (5.5) ve fotoğraf (5.6) formdan bağımsız, hemen kaydedilir.
 */
export function StudentInfoFormPage() {
  const query = useQuery({ queryKey: ['info-form', 'mine'], queryFn: infoFormsApi.getMine })
  const provinces = useQuery({ queryKey: ['provinces'], queryFn: infoFormsApi.provinces, staleTime: Infinity })
  const countries = useQuery({ queryKey: ['countries'], queryFn: infoFormsApi.countries, staleTime: Infinity })
  // Kayıttan sonra düzenleyici yeni değerlerle yeniden kurulur; adım ve mesaj kaybolmasın diye burada tutulur
  const [step, setStep] = useState(1)
  const [message, setMessage] = useState<Message>(null)

  if (query.isError || provinces.isError || countries.isError) {
    return (
      <>
        <PageHeader title="Bilgi formum" />
        <Alert>{errorText(query.error ?? provinces.error ?? countries.error, 'Bilgi formu yüklenemedi.')}</Alert>
      </>
    )
  }
  if (query.isPending || provinces.isPending || countries.isPending) {
    return <Spinner label="Bilgi formu yükleniyor" />
  }
  return (
    <InfoFormEditor
      key={query.data.updatedAt ?? query.data.submittedAt ?? 'new'}
      saved={query.data}
      provinces={provinces.data}
      countries={countries.data}
      step={step}
      setStep={setStep}
      message={message}
      setMessage={setMessage}
    />
  )
}

function InfoFormEditor({
  saved,
  provinces,
  countries,
  step,
  setStep,
  message,
  setMessage,
}: {
  saved: InfoFormResponse
  provinces: ProvinceItem[]
  countries: CountryItem[]
  step: number
  setStep: (step: number) => void
  message: Message
  setMessage: (message: Message) => void
}) {
  const queryClient = useQueryClient()
  const [draft, setDraft] = useState<InfoFormDraft>(() => toDraft(saved.fields))
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [dirty, setDirty] = useState(false)
  const isSubmitted = saved.status === 'Submitted'

  const onFieldErrors = (error: Error) => {
    if (error instanceof ApiError && error.fieldErrors) {
      setErrors(error.fieldErrors)
      window.scrollTo?.({ top: 0 })
    }
  }
  const saveDraft = useMutation({
    mutationFn: (_target: number) => infoFormsApi.saveDraft({ fields: toRequest(draft).fields }),
    onSuccess: (data, target) => {
      setErrors({})
      setMessage('draft')
      setStep(target)
      queryClient.setQueryData(['info-form', 'mine'], data)
      window.scrollTo?.({ top: 0 })
    },
    onError: onFieldErrors,
  })
  const submit = useMutation({
    mutationFn: () => infoFormsApi.submit(toRequest(draft)),
    onSuccess: (data) => {
      setErrors({})
      setMessage('submitted')
      queryClient.setQueryData(['info-form', 'mine'], data)
      window.scrollTo?.({ top: 0 })
    },
    onError: onFieldErrors,
  })

  const change = (update: (current: InfoFormDraft) => InfoFormDraft) => {
    setDraft(update)
    setDirty(true)
    setMessage(null)
  }
  const set = (key: keyof InfoFormDraft, value: string) => change((current) => ({ ...current, [key]: value }))
  const setParent = (parent: 'mother' | 'father', key: keyof ParentDraft, value: string) =>
    change((current) => ({ ...current, [parent]: { ...current[parent], [key]: value } }))

  /** Başka adıma geçer; taslakta önce (değişiklik varsa) kaydeder. Biçim hatası varsa adımda kalır. */
  const go = (target: number) => {
    const found = validateFormat(draft)
    setErrors(found)
    if (Object.keys(found).length > 0) {
      window.scrollTo?.({ top: 0 })
      return
    }
    if (isSubmitted || !dirty) {
      setStep(target)
      window.scrollTo?.({ top: 0 })
      return
    }
    saveDraft.mutate(target)
  }

  const send = (event: FormEvent) => {
    event.preventDefault()
    const found = validateSubmit(draft, saved.scholarships.length)
    setErrors(found)
    if (Object.keys(found).length === 0) {
      submit.mutate()
    }
  }

  const provinceOptions = [{ value: '', label: 'Seçiniz' }, ...provinces.map((p) => ({ value: String(p.code), label: p.name }))]
  // Boş seçenek yok: ülke varsayılan olarak Türkiye'dir. Boş gönderilirse sunucu kayıtlı yurt dışı bilgisini korur
  // (ülke göndermeyen istemciler için) ve öğrenci ülkeyi boşalttığını sanırken eski ülke geri gelirdi.
  const countryOptions = countries.map((c) => ({ value: c.code, label: c.name }))
  const familyInTurkey = draft.familyCountryCode === turkeyCode
  const familyCountry = countries.find((c) => c.code === draft.familyCountryCode)
  const cityOptions = [{ value: '', label: 'Seçiniz' }, ...(familyCountry?.cities ?? []).map((city) => ({ value: city, label: city }))]
  // Ülke değişince önceki ülkenin il/şehir seçimi temizlenir (serbest yazım yok; yalnızca listeden seçilir)
  const setFamilyCountry = (code: string) =>
    change((current) => ({ ...current, familyCountryCode: code, familyProvinceCode: '', familyCity: '' }))
  const errorKeys = Object.keys(errors)
  const missingByStep = (n: number) => saved.completion.missing.filter((m) => m.step === n)
  const errorSteps = [...new Set(errorKeys.map(stepOfKey))].sort((a, b) => a - b)
  const busy = saveDraft.isPending || submit.isPending
  const failed = [saveDraft, submit].find((m) => m.isError && !(m.error instanceof ApiError && m.error.fieldErrors))

  // Kısa bağlayıcılar: alanın değeri, değişikliği ve hatası tek yerden
  const text = (key: keyof InfoFormDraft, label: string, extra: Partial<Parameters<typeof TextField>[0]> = {}) => (
    <TextField label={label} value={draft[key] as string} onChange={(e) => set(key, e.target.value)} error={errors[key]} {...extra} />
  )
  const select = (key: keyof InfoFormDraft, label: string, options: { value: string; label: string }[]) => (
    <Select label={label} options={options} value={draft[key] as string} onChange={(e) => set(key, e.target.value)} error={errors[key]} />
  )
  const yesNo = (key: keyof InfoFormDraft, label: string) => (
    <YesNoField label={label} value={draft[key] as string} onChange={(v) => set(key, v)} error={errors[key]} />
  )
  const area = (key: keyof InfoFormDraft, label: string, maxLength: number) => (
    <TextArea label={label} value={draft[key] as string} maxLength={maxLength} onChange={(e) => set(key, e.target.value)} error={errors[key]} />
  )
  // Formdaki işaret kutuları (ailede engelli birey, ailenin sahip oldukları): işaretli = 'true', boş = ''
  const check = (key: keyof InfoFormDraft, label: string) => (
    <Checkbox label={label} checked={draft[key] === 'true'} onChange={(e) => set(key, e.target.checked ? 'true' : '')} />
  )

  const stepContent: Record<number, ReactNode> = {
    1: (
      <>
        <StudentPhotoCard uploadedAt={saved.photoUploadedAt} />
        <Card title={infoFormSteps[0]}>
          <p className={styles.note}>
            Fakültenin "Öğrenci Bilgi Formu" (TF-ÖİŞL-13) ile aynıdır; gönderdiğinizde danışmanınız formu bu düzende PDF olarak
            alabilir. Adınız, öğrenci numaranız, bölümünüz, öğretim türünüz ve GANO'nuz OBİS'ten otomatik alınır.
          </p>
          <div className={styles.grid}>
            {text('nationalId', 'T.C. kimlik no', { inputMode: 'numeric', maxLength: 11, autoComplete: 'off' })}
            {select('bloodType', 'Kan grubu', optionsOf(bloodTypeLabels))}
            {text('mobilePhone', 'Cep tel no *', { type: 'tel', placeholder: '0532 123 45 67', autoComplete: 'tel' })}
            {text('personalEmail', 'E-posta *', { type: 'email', autoComplete: 'email' })}
            {select('birthProvinceCode', 'Doğum yeri (il) *', provinceOptions)}
            {text('birthDate', 'Doğum tarihi *', { type: 'date' })}
            {text('nationality', 'Uyruğu', { placeholder: 'ör. T.C.' })}
          </div>
        </Card>
      </>
    ),
    2: (
      <Card title={infoFormSteps[1]}>
        <h3 className={styles.subheading}>Adres</h3>
        <div className={styles.grid}>
          {select('housing', 'Kaldığınız yer *', optionsOf(housingLabels))}
          {draft.housing === 'Other' ? text('housingOtherDescription', 'Diğer: kaldığınız yer *') : null}
        </div>
        <div className={styles.stack}>
          {area('familyAddress', 'Ailenizin halen oturmakta olduğu ev adresi', 500)}
          <div className={styles.grid}>
            <Select
              label="Ailenizin yaşadığı ülke *"
              options={countryOptions}
              value={draft.familyCountryCode}
              onChange={(e) => setFamilyCountry(e.target.value)}
              error={errors.familyCountryCode}
            />
            {familyInTurkey
              ? select('familyProvinceCode', 'Ailenizin yaşadığı il *', provinceOptions)
              : draft.familyCountryCode
                ? select('familyCity', 'Ailenizin yaşadığı şehir *', cityOptions)
                : null}
            {text('familyPhone', 'Ailenizin telefon numarası *', { type: 'tel' })}
            {text('highSchool', 'Önceki mezun olduğunuz okul')}
          </div>
        </div>

        <h3 className={styles.subheading}>Sağlık ve özel durumlar</h3>
        <p className={styles.note}>Bu bölüm özel nitelikli kişisel veri içerir; yalnızca danışmanınız ve bölüm başkanınız görür.</p>
        <div className={styles.stack}>
          {yesNo('hasReportedDisability', 'Engel durumu: raporlu bir engeliniz var mı? *')}
          {draft.hasReportedDisability === 'true' ? (
            <div className={styles.grid}>
              {text('disabilityPercentage', 'Engel oranı (%) *', { inputMode: 'numeric' })}
              {text('disabilityDescription', 'Engel türü', { placeholder: 'ör. görme' })}
            </div>
          ) : null}
          {yesNo('hasChronicCondition', 'Kronik hastalığınız var mı? *')}
          {draft.hasChronicCondition === 'true' ? area('chronicConditionDescription', 'Kronik hastalık', 500) : null}
          {yesNo('isMartyrOrVeteranRelative', 'Şehit veya gazi çocuğu musunuz? *')}
          {yesNo('grewUpInStateCare', 'Yetiştirme yurdunda kaldınız mı? *')}
        </div>
      </Card>
    ),
    3: (
      <>
        <div className={styles.parents}>
          <ParentCard title="Anne" prefix="mother" parent={draft.mother} errors={errors} onChange={setParent} />
          <ParentCard title="Baba" prefix="father" parent={draft.father} errors={errors} onChange={setParent} />
        </div>
        {draft.mother.isAlive === 'true' && draft.father.isAlive === 'true' ? (
          <Card>
            <div className={styles.grid}>
              {select('parentsRelationship', 'Anne-baba birlikte mi yaşıyor? *', optionsOf(parentsRelationshipLabels))}
            </div>
          </Card>
        ) : null}
      </>
    ),
    4: (
      <Card title={infoFormSteps[3]}>
        <div className={styles.grid}>
          {text('householdMonthlyIncome', 'Ailenizin ortalama aylık geliri (TL) *', {
            inputMode: 'decimal',
            placeholder: 'ör. 25.000',
            hint: 'Maaş/ücret, kira, yan gelir vb. toplamı',
          })}
          {select('familyHome', 'Ailenizin oturduğu ev *', optionsOf(familyHomeLabels))}
        </div>
        <div className={styles.stack}>
          {yesNo('hasDisabledFamilyMember', 'Ailede engelli birey var mı? *')}
          {draft.hasDisabledFamilyMember === 'true' ? (
            <fieldset className={styles.checks}>
              <legend>Kim? *</legend>
              {check('disabledFamilyMemberIsMother', 'Anne')}
              {check('disabledFamilyMemberIsFather', 'Baba')}
              {check('disabledFamilyMemberIsSibling', 'Kardeş')}
            </fieldset>
          ) : null}
          {draft.hasDisabledFamilyMember === 'true' && draft.disabledFamilyMemberIsSibling === 'true'
            ? text('disabledSiblingDescription', 'Kardeş: açıklama', { placeholder: 'ör. %60 zihinsel' })
            : null}
          <fieldset className={styles.checks}>
            <legend>Ailenizin sahip olduğu (hisseli ya da bütün)</legend>
            {check('ownsSummerHouse', 'Yazlık ev')}
            {check('ownsShop', 'Dükkân')}
            {check('ownsRentalHouse', 'Kira getiren ev')}
            {check('ownsCar', 'Araba')}
          </fieldset>
        </div>
        <h3 className={styles.subheading}>Kardeş sayısı</h3>
        <div className={styles.grid}>
          {text('siblingsInPrimarySchool', 'Okul öncesi, ilköğretim ve ortaokulda okuyan *', { inputMode: 'numeric' })}
          {text('siblingsInHighSchool', 'Lise ve açık öğretimde okuyan *', { inputMode: 'numeric' })}
          {text('siblingsInUniversityInCity', 'Üniversitede (kent içi) okuyan *', { inputMode: 'numeric' })}
          {text('siblingsInUniversityOutOfCity', 'Üniversitede (kent dışı) okuyan *', { inputMode: 'numeric' })}
          {text('siblingCount', 'Toplam kardeş sayısı *', { inputMode: 'numeric' })}
        </div>
      </Card>
    ),
    5: (
      <Card title={infoFormSteps[4]}>
        <p className={styles.note}>
          Burs puanınız bu bilgilerle hesaplanır. Burs, kredi ve çalışma bilgileri fakülte formunun son satırlarına da yazılır;
          diğerleri PDF'e girmez.
        </p>
        <div className={styles.stack}>{yesNo('receivesScholarship', 'Burs veya öğrenim kredisi alıyor musunuz? *')}</div>
        {draft.receivesScholarship === 'true' || saved.scholarships.length > 0 ? <ScholarshipsEditor items={saved.scholarships} /> : null}
        <div className={`${styles.grid} ${styles.spaced}`}>
          {select('employment', 'Çalışıyor musunuz? *', optionsOf(studentEmploymentLabels))}
          {draft.employment && draft.employment !== 'None' ? text('studentMonthlyIncome', 'Aylık geliriniz (TL) *', { inputMode: 'decimal' }) : null}
          {text('householdSize', 'Hanede yaşayan kişi sayısı (siz dahil) *', { inputMode: 'numeric' })}
          {text('realEstateCount', 'Oturulan ev dışındaki gayrimenkul sayısı *', { inputMode: 'numeric', placeholder: '0' })}
          {text('vehicleCount', 'Ailenin araç sayısı *', { inputMode: 'numeric', placeholder: '0' })}
        </div>
        <div className={styles.stack}>
          {yesNo('hasUnreportedHealthIssue', 'Raporu olmayan bir sağlık sorununuz var mı? *')}
          {draft.hasUnreportedHealthIssue === 'true' ? area('unreportedHealthIssueDescription', 'Açıklama', 500) : null}
          {yesNo('isNationalAthlete', 'Milli sporcu musunuz? *')}
          {yesNo('isDisasterVictim', 'Son bir yıl içinde afetzede oldunuz mu? *')}
        </div>
      </Card>
    ),
  }

  const description = isSubmitted
    ? `İlk gönderim ${formatDateTimeWithYear(saved.submittedAt!)}${saved.updatedAt ? ` · son güncelleme ${formatDateTimeWithYear(saved.updatedAt)}` : ''}`
    : 'Danışmanınızın sizi tanıması ve burs değerlendirmesi için formu adım adım doldurun. Her adımda taslak olarak kaydedilir; * işaretli alanlar zorunludur.'

  return (
    <>
      <PageHeader title="Bilgi formum" description={description} />

      <div className={styles.progressHeader}>
        <FormStatusBadge status={saved.status} percent={saved.completion.percent} />
        <FormProgressBar percent={saved.completion.percent} />
      </div>
      <KvkkNote>
        Formdaki bilgileriniz (sağlık, aile ve gelir dahil) açık rızanızla yalnızca danışmanlık ve burs değerlendirmesi için
        işlenir; yalnızca siz, danışmanınız ve bölüm başkanı görür. T.C. kimlik numaranız Excel'e aktarılmaz.
      </KvkkNote>

      <nav aria-label="Formun adımları">
        <ol className={styles.steps}>
          {infoFormSteps.map((title, index) => {
            const n = index + 1
            const missing = n === summaryStep ? [] : missingByStep(n)
            const hasErrors = errorSteps.includes(n)
            const state =
              n === summaryStep
                ? infoFormStatusLabels[saved.status]
                : hasErrors
                  ? 'Hatalı'
                  : missing.length > 0
                    ? `${missing.length} eksik`
                    : 'Tamam'
            const tone = n === summaryStep ? (isSubmitted ? styles.stepDone : '') : hasErrors || missing.length > 0 ? styles.stepMissing : styles.stepDone
            return (
              <li key={title}>
                <button
                  type="button"
                  className={`${styles.step} ${n === step ? styles.stepCurrent : ''}`}
                  aria-current={n === step ? 'step' : undefined}
                  disabled={busy}
                  onClick={() => (n === step ? undefined : go(n))}
                >
                  <span className={styles.stepNumber}>{n}</span>
                  <span className={styles.stepText}>
                    <span className={styles.stepTitle}>{title}</span>
                    <span className={`${styles.stepState} ${tone}`}>{state}</span>
                  </span>
                </button>
              </li>
            )
          })}
        </ol>
      </nav>

      <div className={styles.messages} aria-live="polite">
        {message === 'draft' ? <Alert variant="info">Taslak kaydedildi. Formu son adımda gönderebilirsiniz.</Alert> : null}
        {message === 'submitted' ? (
          <Alert variant="info">Formunuz gönderildi. Danışmanınız ve bölüm başkanınız güncel bilgileri görebilir.</Alert>
        ) : null}
        {errorKeys.length > 0 ? (
          <Alert>
            Formda düzeltilmesi gereken {errorKeys.length} alan var.
            {errorSteps.some((n) => n !== step) ? (
              <>
                {' '}
                Hatalı adımlar:{' '}
                {errorSteps.map((n, i) => (
                  <span key={n}>
                    {i > 0 ? ', ' : ''}
                    <button type="button" className={styles.linkButton} onClick={() => setStep(n)}>
                      {n}. {infoFormSteps[n - 1]}
                    </button>
                  </span>
                ))}
              </>
            ) : (
              ' Hatalar ilgili alanların altında gösteriliyor.'
            )}
          </Alert>
        ) : null}
        {failed ? <Alert>{errorText(failed.error, 'Form kaydedilemedi.')}</Alert> : null}
      </div>

      {step < summaryStep ? (
        <div className={styles.form}>
          {stepContent[step]}
          <div className={styles.stepActions}>
            <Button type="button" variant="secondary" disabled={step === 1 || busy} onClick={() => go(step - 1)}>
              Geri
            </Button>
            <Button type="button" loading={saveDraft.isPending} disabled={busy} onClick={() => go(step + 1)}>
              {isSubmitted ? 'Devam et' : 'Kaydet ve devam et'}
            </Button>
          </div>
        </div>
      ) : (
        <form className={styles.form} onSubmit={send} noValidate>
          <Card
            title="Özet"
            actions={isSubmitted ? <InfoFormPdfButton load={infoFormsApi.pdfMine} fileName="ogrenci-bilgi-formu.pdf" /> : null}
          >
            {saved.completion.missing.length === 0 ? (
              <p className={styles.empty}>Tüm zorunlu alanlar dolu.</p>
            ) : (
              <>
                <p className={styles.note}>
                  Göndermek için {saved.completion.missing.length} zorunlu alanı doldurun
                  {isSubmitted ? ' (form gönderildikten sonra zorunlu hâle gelen alanlar)' : ''}:
                </p>
                <MissingList missing={saved.completion.missing} onGo={(n) => go(n)} />
              </>
            )}
            {isSubmitted && dirty ? (
              <p className={styles.note}>Yaptığınız değişiklikler "Değişiklikleri gönder" ile kaydedilir.</p>
            ) : null}
          </Card>
          <div className={styles.footer}>
            <Checkbox
              label="Yukarıda yer alan bilgilerin tarafımdan doğru ve eksiksiz olarak doldurulduğunu beyan ederim. *"
              checked={draft.declarationAccepted}
              onChange={(e) => {
                const accepted = e.target.checked
                setDraft((current) => ({ ...current, declarationAccepted: accepted }))
                setMessage(null)
              }}
            />
            {errors.declarationAccepted ? <p className={styles.error}>{errors.declarationAccepted}</p> : null}
            <div className={styles.stepActions}>
              <Button type="button" variant="secondary" disabled={busy} onClick={() => go(summaryStep - 1)}>
                Geri
              </Button>
              <Button type="submit" loading={submit.isPending} disabled={busy || (!isSubmitted && saved.completion.percent < 100)}>
                {isSubmitted ? 'Değişiklikleri gönder' : 'Formu gönder'}
              </Button>
            </div>
          </div>
        </form>
      )}
    </>
  )
}

function ParentCard({
  title,
  prefix,
  parent,
  errors,
  onChange,
}: {
  title: string
  prefix: 'mother' | 'father'
  parent: ParentDraft
  errors: Record<string, string>
  onChange: (parent: 'mother' | 'father', key: keyof ParentDraft, value: string) => void
}) {
  const field = (key: keyof ParentDraft, label: string, extra: Partial<Parameters<typeof TextField>[0]> = {}) => (
    <TextField label={label} value={parent[key]} onChange={(e) => onChange(prefix, key, e.target.value)} error={errors[`${prefix}.${key}`]} {...extra} />
  )
  const select = (key: keyof ParentDraft, label: string, options: { value: string; label: string }[]) => (
    <Select label={label} options={options} value={parent[key]} onChange={(e) => onChange(prefix, key, e.target.value)} error={errors[`${prefix}.${key}`]} />
  )
  return (
    <Card title={title}>
      <div className={styles.stack}>
        {field('fullName', 'Adı soyadı')}
        <YesNoField
          label="Hayatta mı? *"
          name={`${prefix}-isAlive`}
          value={parent.isAlive}
          onChange={(v) => onChange(prefix, 'isAlive', v)}
          error={errors[`${prefix}.isAlive`]}
        />
        {parent.isAlive === 'false' ? field('deathYear', 'Vefat yılı', { inputMode: 'numeric' }) : null}
        {parent.isAlive === 'true' ? (
          <>
            {field('phone', 'Cep tel no', { type: 'tel' })}
            {field('occupation', 'Mesleği')}
            <YesNoField
              label="Sosyal güvencesi var mı?"
              name={`${prefix}-hasSocialSecurity`}
              value={parent.hasSocialSecurity}
              onChange={(v) => onChange(prefix, 'hasSocialSecurity', v)}
              error={errors[`${prefix}.hasSocialSecurity`]}
            />
            {field('workplace', 'İş yerinin adı')}
            {field('monthlyIncome', 'Aylık geliri (TL)', { inputMode: 'decimal' })}
          </>
        ) : null}
        {select('education', 'Öğrenim durumu', optionsOf(educationLevelLabels))}
      </div>
    </Card>
  )
}
