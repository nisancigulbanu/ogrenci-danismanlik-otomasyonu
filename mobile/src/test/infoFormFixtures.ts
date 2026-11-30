import type { InfoFormFields, InfoFormResponse } from '../api/types'

/** Doldurulmuş, geçerli bir bilgi formu (Konya doğumlu, ailesi Ankara'da, babası vefat etmiş). */
export const filledFields: InfoFormFields = {
  birthDate: '2003-05-10',
  birthProvinceCode: 42,
  gender: 'Male',
  maritalStatus: 'Single',
  bloodType: 'AbPositive',
  mobilePhone: '0532 123 45 67',
  personalEmail: 'mehmet@example.com',
  housing: 'KykDormitory',
  currentAddress: null,
  highSchool: 'Konya Anadolu Lisesi',
  foreignLanguages: 'İngilizce B1',
  hobbies: null,
  hasReportedDisability: true,
  disabilityPercentage: 40,
  disabilityDescription: 'İşitme',
  hasUnreportedHealthIssue: false,
  unreportedHealthIssueDescription: null,
  hasChronicCondition: false,
  chronicConditionDescription: null,
  isMartyrOrVeteranRelative: true,
  grewUpInStateCare: false,
  isNationalAthlete: false,
  isDisasterVictim: false,
  mother: { fullName: 'Ayşe Yılmaz', isAlive: true, deathYear: null, phone: '0532 000 00 00', education: 'Primary', employment: 'NotWorking', occupation: null, monthlyIncome: null },
  father: { fullName: 'Ali Yılmaz', isAlive: false, deathYear: 2020, phone: null, education: 'HighSchool', employment: null, occupation: null, monthlyIncome: null },
  parentsRelationship: null,
  familyProvinceCode: 6,
  familyAddress: null,
  householdSize: 4,
  householdMonthlyIncome: 25000.5,
  familyHome: 'Rented',
  realEstateCount: 0,
  vehicleCount: 1,
  hasDisabledOrDependentFamilyMember: false,
  disabledOrDependentFamilyMemberDescription: null,
  siblingCount: 2,
  siblingsInUniversity: 1,
  siblingsInHighSchool: 1,
  siblingsInPrimarySchool: 0,
  employment: 'PartTime',
  studentMonthlyIncome: 8000,
  otherNotes: null,
  receivesScholarship: true,
}

/** Henüz doldurulmamış form yanıtı. */
export function emptyForm(studentId: number, canEdit: boolean): InfoFormResponse {
  return { studentId, fields: null, birthProvinceName: null, familyProvinceName: null, submittedAt: null, updatedAt: null, canEdit, scholarships: [], photoUploadedAt: null }
}

export function filledForm(studentId: number, canEdit: boolean): InfoFormResponse {
  return {
    studentId,
    fields: filledFields,
    birthProvinceName: 'Konya',
    familyProvinceName: 'Ankara',
    submittedAt: '2026-11-20T09:00:00Z',
    updatedAt: null,
    canEdit,
    photoUploadedAt: null,
    scholarships: [
      { id: 1, type: 'KykLoan', name: 'KYK Öğrenim Kredisi', monthlyAmount: 3000, isRepayable: true },
      { id: 2, type: 'Other', name: 'Türkiye Diyanet Vakfı', monthlyAmount: 1500, isRepayable: false },
    ],
  }
}

export const provinces = [
  { code: 6, name: 'Ankara' },
  { code: 34, name: 'İstanbul' },
  { code: 42, name: 'Konya' },
]
