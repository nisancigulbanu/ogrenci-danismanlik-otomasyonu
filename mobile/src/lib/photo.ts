/** Fotoğraf sınırı: sunucudaki PhotoRules.MaxBytes ile aynı (2 MB). */
export const MAX_PHOTO_BYTES = 2 * 1024 * 1024

/** Seçilen dosyanın ön kontrolü (asıl denetim sunucuda, dosya içeriğinden). Uygunsa null. */
export function photoFileError(file: { type: string; size: number }): string | null {
  if (file.type !== 'image/jpeg' && file.type !== 'image/png') return 'Fotoğraf JPG veya PNG biçiminde olmalıdır.'
  if (file.size === 0) return 'Fotoğraf dosyası boş.'
  if (file.size > MAX_PHOTO_BYTES) return 'Fotoğraf en fazla 2 MB olabilir.'
  return null
}
