import type { ScholarshipScore, ScholarshipScoringConfig } from '../api/types'

/** Sunucudaki ScholarshipScoringConfig.Defaults ile aynı (hocanın formu; net asgari ücret boş). */
export const defaultScoringSettings: ScholarshipScoringConfig = {
  netMinimumWage: null,
  needThreshold: 60,
  priorityBonus: 20,
  incomeBand1Percent: 25,
  incomeBand1Points: 40,
  incomeBand2Percent: 40,
  incomeBand2Points: 30,
  incomeBand3Percent: 60,
  incomeBand3Points: 20,
  incomeBand4Percent: 80,
  incomeBand4Points: 10,
  incomeAbovePoints: 0,
  incomeMax: 40,
  bothParentsDeceasedPoints: 20,
  oneParentDeceasedPoints: 12,
  parentsSeparatedPoints: 8,
  disabledFamilyMemberPoints: 8,
  familyMax: 20,
  familyRentPoints: 6,
  privateHousingPoints: 9,
  kykDormitoryPoints: 5,
  withFamilyPoints: 0,
  housingMax: 15,
  universitySiblingPoints: 4,
  universitySiblingMax: 8,
  schoolSiblingPoints: 2,
  schoolSiblingMax: 6,
  siblingsMax: 10,
  noIncomePoints: 10,
  loanOnlyPoints: 7,
  partTimePoints: 5,
  grantPoints: 2,
  fullTimePoints: 0,
  incomeStatusMax: 10,
  gpaHighMin: 3,
  gpaHighPoints: 5,
  gpaMidMin: 2.5,
  gpaMidPoints: 3,
  gpaLowMin: 2,
  gpaLowPoints: 1,
  gpaMax: 5,
  realEstateWarningCount: 2,
  vehicleWarningCount: 2,
}

/** Formu doldurulmamış öğrencinin puan yanıtı. */
export function noFormScore(studentId: number): ScholarshipScore {
  return {
    studentId,
    total: null,
    threshold: 60,
    needsMealScholarship: null,
    reason: 'Öğrenci bilgi formunu henüz doldurmadı; puan hesaplanamıyor.',
    categories: [],
    priorityGroups: [],
    priorityBonus: 0,
    warnings: [],
  }
}

/** Hesaplanmış örnek puan: 30 + 12 + 11 + 4 + 7 + 3 + 20 ek puan = 87. */
export const sampleScore: ScholarshipScore = {
  studentId: 1,
  total: 87,
  threshold: 60,
  needsMealScholarship: true,
  reason: null,
  categories: [
    { code: 'A', title: 'Kişi başı gelir', points: 30, max: 40, detail: "kişi başı 6.500 TL, net asgari ücretin %29,5'i" },
    { code: 'B', title: 'Aile ve sosyal durum', points: 12, max: 20, detail: 'anne veya babadan biri vefat etmiş' },
    { code: 'C', title: 'Barınma', points: 11, max: 15, detail: 'ailesi kirada, KYK yurdunda' },
    { code: 'D', title: 'Okuyan kardeş', points: 4, max: 10, detail: 'üniversitede 1, lise/ilköğretimde 0 kardeş' },
    { code: 'E', title: 'Öğrencinin geliri ve bursu', points: 7, max: 10, detail: 'yalnızca geri ödemeli kredi alıyor' },
    { code: 'F', title: 'GANO', points: 3, max: 5, detail: 'GANO 2.50' },
  ],
  priorityGroups: ['Şehit/gazi yakını'],
  priorityBonus: 20,
  warnings: ['Disiplin cezası var (OBİS)'],
}
