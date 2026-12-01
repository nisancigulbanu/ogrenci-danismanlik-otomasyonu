import { useQuery } from '@tanstack/react-query'
import { StyleSheet, View } from 'react-native'
import { infoFormsApi } from '../../api/infoForms'
import type { BloodType, StudentStatus } from '../../api/types'
import { studentStatusLabels } from '../../lib/format'
import { bloodTypeLabels } from '../../lib/infoForm'
import { spacing } from '../../theme'
import { choices, ChoiceField, ProvinceField } from '../infoForm'
import { Checkbox } from '../kit'
import { TextField } from '../ui'

/**
 * Öğrencilerim filtreleri (5.8; web'deki StudentListPage'in "Daha fazla filtre" paneli). Tüm değerler metin olarak
 * tutulur ('' = seçilmedi); API parametrelerine studentFilterParams çevirir. Sunucu yalnızca danışmanın aktif
 * öğrencilerinde filtreler.
 */
export interface StudentFilterState {
  obisStatus: string
  canGraduate: string
  gpaMin: string
  formFilled: string
  birthProvinceCode: string
  familyProvinceCode: string
  bloodType: string
  scholarship: string
  scoreMin: string
  needsMealScholarship: string
  martyr: boolean
  reportedDisability: boolean
  unreportedHealthIssue: boolean
}

export const emptyStudentFilters: StudentFilterState = {
  obisStatus: '',
  canGraduate: '',
  gpaMin: '',
  formFilled: '',
  birthProvinceCode: '',
  familyProvinceCode: '',
  bloodType: '',
  scholarship: '',
  scoreMin: '',
  needsMealScholarship: '',
  martyr: false,
  reportedDisability: false,
  unreportedHealthIssue: false,
}

const yesNo = [
  { value: 'true', label: 'Evet' },
  { value: 'false', label: 'Hayır' },
]
const scholarshipOptions = [
  { value: 'any', label: 'Alanlar' },
  { value: 'none', label: 'Almayanlar' },
  { value: 'kyk', label: 'KYK bursu/kredisi' },
]

/** Seçili filtre sayısı ("Filtreler (3)"). */
export function activeFilterCount(f: StudentFilterState): number {
  return Object.entries(f).filter(([, v]) => v !== '' && v !== false).length
}

/** Durum → API parametreleri. Geçersiz sayılar gönderilmez (ör. GANO "üç"). */
export function studentFilterParams(f: StudentFilterState) {
  const gpa = Number(f.gpaMin.trim().replace(',', '.'))
  const score = Number(f.scoreMin.trim())
  const bool = (v: string) => (v === '' ? undefined : v === 'true')
  return {
    obisStatus: (f.obisStatus || undefined) as StudentStatus | undefined,
    canGraduate: bool(f.canGraduate),
    gpaMin: f.gpaMin.trim() && Number.isFinite(gpa) && gpa >= 0 && gpa <= 4 ? gpa : undefined,
    formFilled: bool(f.formFilled),
    birthProvinceCode: f.birthProvinceCode ? Number(f.birthProvinceCode) : undefined,
    familyProvinceCode: f.familyProvinceCode ? Number(f.familyProvinceCode) : undefined,
    bloodType: (f.bloodType || undefined) as BloodType | undefined,
    scholarship: (f.scholarship || undefined) as 'any' | 'none' | 'kyk' | undefined,
    scoreMin: /^\d+$/.test(f.scoreMin.trim()) && score <= 100 ? score : undefined,
    needsMealScholarship: bool(f.needsMealScholarship),
    martyrOrVeteranRelative: f.martyr || undefined,
    reportedDisability: f.reportedDisability || undefined,
    unreportedHealthIssue: f.unreportedHealthIssue || undefined,
  }
}

export function StudentFilters({ value, onChange }: { value: StudentFilterState; onChange: (next: StudentFilterState) => void }) {
  const provinces = useQuery({ queryKey: ['provinces'], queryFn: infoFormsApi.provinces, staleTime: Infinity })
  const set = <K extends keyof StudentFilterState>(key: K, v: StudentFilterState[K]) => onChange({ ...value, [key]: v })
  // Seçili çipe tekrar basınca seçim kalkar (çiplerde "Tümü" yerine)
  const toggle = (key: keyof StudentFilterState) => (v: string) => set(key, (value[key] === v ? '' : v) as never)
  return (
    <View style={styles.panel} testID="student-filters">
      <ChoiceField label="Öğrenim durumu (OBS)" options={choices(studentStatusLabels)} value={value.obisStatus} onChange={toggle('obisStatus')} />
      <ChoiceField label="Mezun olabilir (OBS)" options={yesNo} value={value.canGraduate} onChange={toggle('canGraduate')} />
      <TextField label="GANO en az" keyboardType="decimal-pad" placeholder="ör. 3,50" value={value.gpaMin} onChangeText={(v) => set('gpaMin', v)} />
      <ChoiceField
        label="Bilgi formu"
        options={[
          { value: 'true', label: 'Doldurmuş' },
          { value: 'false', label: 'Doldurmamış' },
        ]}
        value={value.formFilled}
        onChange={toggle('formFilled')}
      />
      <ProvinceField
        label="Doğum yeri (il)"
        provinces={provinces.data ?? []}
        value={value.birthProvinceCode}
        onChange={(v) => set('birthProvinceCode', v)}
      />
      <ProvinceField
        label="Ailenin yaşadığı il"
        provinces={provinces.data ?? []}
        value={value.familyProvinceCode}
        onChange={(v) => set('familyProvinceCode', v)}
      />
      <ChoiceField label="Kan grubu" options={choices(bloodTypeLabels)} value={value.bloodType} onChange={toggle('bloodType')} />
      <ChoiceField label="Burs" options={scholarshipOptions} value={value.scholarship} onChange={toggle('scholarship')} />
      <TextField label="Burs puanı en az" keyboardType="number-pad" placeholder="ör. 70" value={value.scoreMin} onChangeText={(v) => set('scoreMin', v)} />
      <ChoiceField label="Yemek bursu ihtiyacı" options={yesNo} value={value.needsMealScholarship} onChange={toggle('needsMealScholarship')} />
      <Checkbox label="Şehit/gazi yakını" checked={value.martyr} onChange={(v) => set('martyr', v)} />
      <Checkbox label="Resmi (raporlu) engelli" checked={value.reportedDisability} onChange={(v) => set('reportedDisability', v)} />
      <Checkbox
        label="Gayriresmi engelli (raporsuz sağlık sorunu)"
        checked={value.unreportedHealthIssue}
        onChange={(v) => set('unreportedHealthIssue', v)}
      />
    </View>
  )
}

const styles = StyleSheet.create({
  panel: { gap: spacing.md },
})
