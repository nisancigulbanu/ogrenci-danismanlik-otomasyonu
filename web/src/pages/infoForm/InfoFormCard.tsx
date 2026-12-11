import { useQuery } from '@tanstack/react-query'
import { Mail } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { infoFormsApi } from '../../api/infoForms'
import type { InfoFormResponse, ParentInfo } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Spinner } from '../../components/Spinner'
import { ComposeEmailDialog } from '../emails/ComposeEmailDialog'
import { formatDate, formatDateTimeWithYear } from '../../lib/format'
import {
  bloodTypeLabels,
  educationLevelLabels,
  familyHomeLabels,
  formatAmount,
  housingLabels,
  parentsRelationshipLabels,
  studentEmploymentLabels,
  yesNo,
} from '../../lib/infoForm'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './InfoForm.module.css'
import { FormProgressBar, FormStatusBadge, MissingList } from './FormProgress'
import { InfoFormPdfButton } from './InfoFormPdfButton'
import { StudentPhotoView } from './PhotoCard'
import { ScholarshipList } from './ScholarshipsEditor'

/**
 * Öğrenci detayında bilgi formu, salt okunur. Danışman kendi aktif öğrencisi için, bölüm başkanı bölümündeki
 * her öğrenci için görür (yetki sunucuda; her görüntüleme kayda geçer). Bölümler kapalı başlar: sağlık gibi özel
 * nitelikli bilgiler ekranda ancak açıkça istenince görünür. Form gönderilmişse fakülte formu düzeninde PDF indirilebilir (6.1).
 * 8.2: kartın başında durum (gönderildi / taslak / açılmadı), doluluk ve eksik zorunlu alanlar; taslağın değerleri
 * "öğrenci henüz göndermedi" uyarısıyla salt okunur görünür (PDF ve burs puanı yalnızca gönderilmiş formdan).
 */
export function InfoFormCard({
  studentId,
  studentNumber,
  studentName,
  canSendReminder = false,
}: {
  studentId: number
  studentNumber: string
  studentName?: string
  canSendReminder?: boolean
}) {
  const [reminderOpen, setReminderOpen] = useState(false)
  const query = useQuery({ queryKey: ['info-form', studentId], queryFn: () => infoFormsApi.getForStudent(studentId) })
  const showReminder = Boolean(canSendReminder && query.data && query.data.status !== 'Submitted')
  return (
    <Card
      title="Bilgi formu"
      actions={
        query.data?.status === 'Submitted' ? (
          <InfoFormPdfButton load={() => infoFormsApi.pdfForStudent(studentId)} fileName={`ogrenci-bilgi-formu-${studentNumber}.pdf`} />
        ) : showReminder ? (
          <Button variant="secondary" onClick={() => setReminderOpen(true)}>
            <Mail size={16} aria-hidden="true" /> Hatırlatma maili gönder
          </Button>
        ) : null
      }
    >
      {query.isError ? (
        <Alert>{errorText(query.error, 'Bilgi formu yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Bilgi formu yükleniyor" />
      ) : (
        <InfoFormView form={query.data} />
      )}
      {reminderOpen ? (
        <ComposeEmailDialog
          recipients={{ studentIds: [studentId] }}
          initialTemplateKey="builtin:bilgi-formu"
          scope={studentName ? `${studentName} (${studentNumber})` : studentNumber}
          onClose={() => setReminderOpen(false)}
        />
      ) : null}
    </Card>
  )
}

function Item({ label, children, wide }: { label: string; children: ReactNode; wide?: boolean }) {
  return (
    <div className={`${styles.item} ${wide ? styles.wide : ''}`}>
      <dt>{label}</dt>
      <dd>{children === null || children === undefined || children === '' ? '—' : children}</dd>
    </div>
  )
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <details className={styles.section}>
      <summary>{title}</summary>
      <dl className={styles.list}>{children}</dl>
    </details>
  )
}

function label<T extends string>(labels: Record<T, string>, value: T | null | undefined): string | null {
  return value ? labels[value] : null
}

function ParentItems({ parent }: { parent: ParentInfo | null | undefined }) {
  return (
    <>
      <Item label="Adı soyadı">{parent?.fullName}</Item>
      {parent?.isAlive ? (
        <>
          <Item label="Cep tel no">{parent.phone}</Item>
          <Item label="Mesleği">{parent.occupation}</Item>
          <Item label="Sosyal güvence">{parent.hasSocialSecurity === null ? null : parent.hasSocialSecurity ? 'Var' : 'Yok'}</Item>
          <Item label="İş yerinin adı">{parent.workplace}</Item>
          <Item label="Aylık geliri">{parent.monthlyIncome === null ? null : formatAmount(parent.monthlyIncome)}</Item>
        </>
      ) : null}
      <Item label="Öğrenim durumu">{label(educationLevelLabels, parent?.education)}</Item>
      <Item label="Hayatta olma durumu">
        {parent?.isAlive === false ? `Vefat etti${parent.deathYear ? ` (${parent.deathYear})` : ''}` : parent?.isAlive ? 'Sağ' : null}
      </Item>
    </>
  )
}

/** "Anne, kardeş (açıklama)" */
function disabledMembers(f: NonNullable<InfoFormResponse['fields']>): string {
  if (f.hasDisabledFamilyMember === null) return '—'
  if (!f.hasDisabledFamilyMember) return 'Yok'
  const who = [
    f.disabledFamilyMemberIsMother && 'Anne',
    f.disabledFamilyMemberIsFather && 'Baba',
    f.disabledFamilyMemberIsSibling && `Kardeş${f.disabledSiblingDescription ? ` (${f.disabledSiblingDescription})` : ''}`,
  ].filter(Boolean)
  return who.join(', ')
}

/** Formun durumu, doluluğu ve eksik zorunlu alanları (danışman ve bölüm başkanı için). */
function FormProgressSummary({ form }: { form: InfoFormResponse }) {
  return (
    <div className={styles.view}>
      <div className={styles.progressHeader}>
        <FormStatusBadge status={form.status} percent={form.completion.percent} />
        <FormProgressBar percent={form.completion.percent} />
      </div>
      {form.completion.missing.length > 0 ? (
        <details className={styles.section}>
          <summary>Eksik zorunlu alanlar ({form.completion.missing.length})</summary>
          <MissingList missing={form.completion.missing} />
        </details>
      ) : null}
    </div>
  )
}

/** Evet/hayır sorusunun gösterimi: cevaplanmamışsa (taslak) "—". */
function answer(value: boolean | null | undefined, yes: string, no = 'Yok'): string | null {
  return value === true ? yes : value === false ? no : null
}

const count = (value: number | null | undefined) => (value === null || value === undefined ? '—' : String(value))

export function InfoFormView({ form }: { form: InfoFormResponse }) {
  const f = form.fields
  if (!f) {
    return (
      <div className={styles.view}>
        {form.photoUploadedAt ? <StudentPhotoView studentId={form.studentId} uploadedAt={form.photoUploadedAt} name="Öğrencinin" /> : null}
        <FormProgressSummary form={form} />
        <p className={styles.empty}>Öğrenci formu henüz açmadı.</p>
      </div>
    )
  }
  const priority = [
    f.isMartyrOrVeteranRelative && 'Şehit veya gazi çocuğu',
    f.grewUpInStateCare && 'Yetiştirme yurdunda kaldı',
    f.isNationalAthlete && 'Milli sporcu',
    f.isDisasterVictim && 'Afetzede (son 1 yıl)',
  ].filter((x): x is string => Boolean(x))

  return (
    <div className={styles.view}>
      <StudentPhotoView studentId={form.studentId} uploadedAt={form.photoUploadedAt} name="Öğrencinin" />
      <FormProgressSummary form={form} />
      {form.status === 'Draft' ? (
        <Alert variant="info">Taslak — öğrenci henüz göndermedi. Değerler değişebilir; burs puanı ve PDF gönderildikten sonra oluşur.</Alert>
      ) : null}
      <p className={styles.meta}>
        {form.submittedAt ? `İlk gönderim ${formatDateTimeWithYear(form.submittedAt)}` : 'Taslak'}
        {form.updatedAt ? ` · son ${form.submittedAt ? 'güncelleme' : 'kayıt'} ${formatDateTimeWithYear(form.updatedAt)}` : ''}
      </p>
      {priority.length > 0 ? (
        <ul className={styles.badges} aria-label="Öncelikli gruplar">
          {priority.map((p) => (
            <li key={p}>
              <Badge tone="info">{p}</Badge>
            </li>
          ))}
        </ul>
      ) : null}

      <Section title="Kimlik, iletişim ve adres">
        <Item label="T.C. kimlik no">{f.nationalId}</Item>
        <Item label="Kan grubu">{label(bloodTypeLabels, f.bloodType)}</Item>
        <Item label="Cep tel no">{f.mobilePhone}</Item>
        <Item label="E-posta">{f.personalEmail}</Item>
        <Item label="Doğum yeri / tarihi">
          {[form.birthProvinceName, f.birthDate ? formatDate(f.birthDate) : null].filter(Boolean).join(' / ')}
        </Item>
        <Item label="Uyruğu">{f.nationality}</Item>
        <Item label="Kaldığı yer">
          {f.housing === 'Other' ? `Diğer: ${f.housingOtherDescription ?? ''}` : label(housingLabels, f.housing)}
        </Item>
        <Item label="Önceki mezun olduğu okul">{f.highSchool}</Item>
        <Item label="Ailesinin adresi ve telefonu" wide>
          {[f.familyAddress, form.familyProvinceName, f.familyPhone ? `Tel: ${f.familyPhone}` : null].filter(Boolean).join(' · ')}
        </Item>
      </Section>

      <Section title="Sağlık ve özel durumlar">
        <Item label="Engel durumu">
          {answer(
            f.hasReportedDisability,
            `%${f.disabilityPercentage ?? '—'}${f.disabilityDescription ? ` ${f.disabilityDescription}` : ''}`,
          )}
        </Item>
        <Item label="Kronik hastalık">{answer(f.hasChronicCondition, `Var: ${f.chronicConditionDescription ?? ''}`)}</Item>
        <Item label="Şehit veya gazi çocuğu">{yesNo(f.isMartyrOrVeteranRelative)}</Item>
        <Item label="Yetiştirme yurdunda kaldı">{yesNo(f.grewUpInStateCare)}</Item>
      </Section>

      <Section title="Anne">
        <ParentItems parent={f.mother} />
      </Section>
      <Section title="Baba">
        <ParentItems parent={f.father} />
      </Section>

      <Section title="Aile">
        <Item label="Anne-baba birlikte mi?">{label(parentsRelationshipLabels, f.parentsRelationship)}</Item>
        <Item label="Ailede engelli birey">{disabledMembers(f)}</Item>
        <Item label="Ailenin ortalama aylık geliri">{formatAmount(f.householdMonthlyIncome)}</Item>
        <Item label="Ailenin oturduğu ev">{label(familyHomeLabels, f.familyHome)}</Item>
        <Item label="Ailenin sahip olduğu" wide>
          {[f.ownsSummerHouse && 'Yazlık ev', f.ownsShop && 'Dükkân', f.ownsRentalHouse && 'Kira getiren ev', f.ownsCar && 'Araba']
            .filter(Boolean)
            .join(', ') || 'Hiçbiri'}
        </Item>
        <Item label="Kardeşler" wide>
          {`Toplam ${count(f.siblingCount)} · okul öncesi/ilköğretim/ortaokul ${count(f.siblingsInPrimarySchool)}, ` +
            `lise ${count(f.siblingsInHighSchool)}, üniversite kent içi ${count(f.siblingsInUniversityInCity)}, ` +
            `kent dışı ${count(f.siblingsInUniversityOutOfCity)}`}
        </Item>
      </Section>

      <Section title="Burs değerlendirme bilgileri">
        <Item label="Burs veya kredi alıyor mu?">{yesNo(f.receivesScholarship)}</Item>
        <Item label="Çalışma durumu">{label(studentEmploymentLabels, f.employment)}</Item>
        <Item label="Burslar ve krediler" wide>
          <ScholarshipList items={form.scholarships} />
        </Item>
        {f.employment && f.employment !== 'None' ? <Item label="Aylık geliri">{formatAmount(f.studentMonthlyIncome)}</Item> : null}
        <Item label="Hanedeki kişi sayısı">{f.householdSize}</Item>
        <Item label="Gayrimenkul / araç">{`${count(f.realEstateCount)} gayrimenkul, ${count(f.vehicleCount)} araç`}</Item>
        <Item label="Raporsuz sağlık sorunu">{answer(f.hasUnreportedHealthIssue, `Var: ${f.unreportedHealthIssueDescription ?? ''}`)}</Item>
        <Item label="Milli sporcu">{yesNo(f.isNationalAthlete)}</Item>
        <Item label="Afetzede (son 1 yıl)">{yesNo(f.isDisasterVictim)}</Item>
      </Section>
    </div>
  )
}
