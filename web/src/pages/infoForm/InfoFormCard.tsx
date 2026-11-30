import { useQuery } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { infoFormsApi } from '../../api/infoForms'
import type { InfoFormResponse, ParentInfo } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Card } from '../../components/Card'
import { Spinner } from '../../components/Spinner'
import { formatDate, formatDateTimeWithYear } from '../../lib/format'
import {
  bloodTypeLabels,
  educationLevelLabels,
  employmentStatusLabels,
  familyHomeLabels,
  formatAmount,
  genderLabels,
  housingLabels,
  maritalStatusLabels,
  parentsRelationshipLabels,
  studentEmploymentLabels,
  yesNo,
} from '../../lib/infoForm'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './InfoForm.module.css'
import { StudentPhotoView } from './PhotoCard'
import { ScholarshipList } from './ScholarshipsEditor'

/**
 * Öğrenci detayında bilgi formu (5.4), salt okunur. Danışman kendi aktif öğrencisi için, bölüm başkanı bölümündeki
 * her öğrenci için görür (yetki sunucuda; her görüntüleme kayda geçer). Bölümler kapalı başlar: sağlık gibi özel
 * nitelikli bilgiler ekranda ancak açıkça istenince görünür.
 */
export function InfoFormCard({ studentId }: { studentId: number }) {
  const query = useQuery({ queryKey: ['info-form', studentId], queryFn: () => infoFormsApi.getForStudent(studentId) })
  return (
    <Card title="Bilgi formu">
      {query.isError ? (
        <Alert>{errorText(query.error, 'Bilgi formu yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Bilgi formu yükleniyor" />
      ) : (
        <InfoFormView form={query.data} />
      )}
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
      <Item label="Hayatta mı?">
        {parent?.isAlive === false ? `Hayır${parent.deathYear ? ` (vefat ${parent.deathYear})` : ''}` : yesNo(parent?.isAlive)}
      </Item>
      <Item label="Öğrenim durumu">{label(educationLevelLabels, parent?.education)}</Item>
      {parent?.isAlive ? (
        <>
          <Item label="Telefonu">{parent.phone}</Item>
          <Item label="Çalışma durumu">{label(employmentStatusLabels, parent.employment)}</Item>
          <Item label="Mesleği">{parent.occupation}</Item>
          <Item label="Aylık geliri">{parent.monthlyIncome === null ? null : formatAmount(parent.monthlyIncome)}</Item>
        </>
      ) : null}
    </>
  )
}

export function InfoFormView({ form }: { form: InfoFormResponse }) {
  const f = form.fields
  if (!f) {
    return (
      <div className={styles.view}>
        {form.photoUploadedAt ? <StudentPhotoView studentId={form.studentId} uploadedAt={form.photoUploadedAt} name="Öğrencinin" /> : null}
        <p className={styles.empty}>Öğrenci formu henüz doldurmadı.</p>
      </div>
    )
  }
  const priority = [
    f.isMartyrOrVeteranRelative && 'Şehit/gazi yakını',
    f.grewUpInStateCare && 'Devlet korumasında büyüdü',
    f.isNationalAthlete && 'Milli sporcu',
    f.isDisasterVictim && 'Afetzede (son 1 yıl)',
  ].filter((x): x is string => Boolean(x))

  return (
    <div className={styles.view}>
      <StudentPhotoView studentId={form.studentId} uploadedAt={form.photoUploadedAt} name="Öğrencinin" />
      <p className={styles.meta}>
        İlk gönderim {formatDateTimeWithYear(form.submittedAt!)}
        {form.updatedAt ? ` · son güncelleme ${formatDateTimeWithYear(form.updatedAt)}` : ''}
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

      <Section title="Kişisel bilgiler">
        <Item label="Doğum tarihi">{f.birthDate ? formatDate(f.birthDate) : null}</Item>
        <Item label="Doğum yeri">{form.birthProvinceName}</Item>
        <Item label="Cinsiyet">{label(genderLabels, f.gender)}</Item>
        <Item label="Medeni hâl">{label(maritalStatusLabels, f.maritalStatus)}</Item>
        <Item label="Kan grubu">{label(bloodTypeLabels, f.bloodType)}</Item>
        <Item label="Cep telefonu">{f.mobilePhone}</Item>
        <Item label="Kişisel e-posta">{f.personalEmail}</Item>
        <Item label="Kaldığı yer">{label(housingLabels, f.housing)}</Item>
        <Item label="Adresi" wide>
          {f.currentAddress}
        </Item>
        <Item label="Mezun olduğu lise">{f.highSchool}</Item>
        <Item label="Yabancı dil">{f.foreignLanguages}</Item>
        <Item label="Hobileri ve becerileri" wide>
          {f.hobbies}
        </Item>
      </Section>

      <Section title="Sağlık ve özel durumlar">
        <Item label="Raporlu engel">{f.hasReportedDisability ? `Evet, %${f.disabilityPercentage}` : yesNo(f.hasReportedDisability)}</Item>
        {f.hasReportedDisability ? <Item label="Engel açıklaması">{f.disabilityDescription}</Item> : null}
        <Item label="Raporsuz sağlık sorunu">{yesNo(f.hasUnreportedHealthIssue)}</Item>
        {f.hasUnreportedHealthIssue ? <Item label="Açıklama">{f.unreportedHealthIssueDescription}</Item> : null}
        <Item label="Kronik hastalık / sürekli ilaç">{yesNo(f.hasChronicCondition)}</Item>
        {f.hasChronicCondition ? <Item label="Açıklama">{f.chronicConditionDescription}</Item> : null}
        <Item label="Şehit/gazi yakını">{yesNo(f.isMartyrOrVeteranRelative)}</Item>
        <Item label="Devlet korumasında büyüdü">{yesNo(f.grewUpInStateCare)}</Item>
        <Item label="Milli sporcu">{yesNo(f.isNationalAthlete)}</Item>
        <Item label="Afetzede (son 1 yıl)">{yesNo(f.isDisasterVictim)}</Item>
      </Section>

      <Section title="Anne">
        <ParentItems parent={f.mother} />
      </Section>
      <Section title="Baba">
        <ParentItems parent={f.father} />
      </Section>

      <Section title="Aile ve ekonomik durum">
        <Item label="Anne-babanın durumu">{label(parentsRelationshipLabels, f.parentsRelationship)}</Item>
        <Item label="Ailenin yaşadığı il">{form.familyProvinceName}</Item>
        <Item label="Aile adresi" wide>
          {f.familyAddress}
        </Item>
        <Item label="Hanedeki kişi sayısı">{f.householdSize}</Item>
        <Item label="Hanenin aylık geliri">{formatAmount(f.householdMonthlyIncome)}</Item>
        <Item label="Ailenin oturduğu ev">{label(familyHomeLabels, f.familyHome)}</Item>
        <Item label="Gayrimenkul / araç">{`${f.realEstateCount ?? 0} gayrimenkul, ${f.vehicleCount ?? 0} araç`}</Item>
        <Item label="Ailede engelli/bakıma muhtaç birey">{yesNo(f.hasDisabledOrDependentFamilyMember)}</Item>
        {f.hasDisabledOrDependentFamilyMember ? <Item label="Açıklama">{f.disabledOrDependentFamilyMemberDescription}</Item> : null}
        <Item label="Kardeşler" wide>
          {`${f.siblingCount} kardeş · üniversitede ${f.siblingsInUniversity}, lisede ${f.siblingsInHighSchool}, ilköğretimde ${f.siblingsInPrimarySchool}`}
        </Item>
      </Section>

      <Section title="Geliri, bursları ve diğer">
        <Item label="Çalışma durumu">{label(studentEmploymentLabels, f.employment)}</Item>
        {f.employment && f.employment !== 'None' ? <Item label="Aylık geliri">{formatAmount(f.studentMonthlyIncome)}</Item> : null}
        <Item label="Burs veya kredi alıyor mu?">{yesNo(f.receivesScholarship)}</Item>
        <Item label="Burslar ve krediler" wide>
          <ScholarshipList items={form.scholarships} />
        </Item>
        <Item label="Belirtmek istedikleri" wide>
          {f.otherNotes}
        </Item>
      </Section>
    </div>
  )
}
