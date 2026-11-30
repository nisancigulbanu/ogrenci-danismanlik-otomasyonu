import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as ImagePicker from 'expo-image-picker'
import { useState } from 'react'
import { Image, StyleSheet, View } from 'react-native'
import { infoFormsApi } from '../api/infoForms'
import type { InfoFormResponse } from '../api/types'
import { errorText } from '../hooks/mutations'
import { photoFileError } from '../lib/photo'
import { colors, fontSizes, radii, spacing } from '../theme'
import { Card } from './kit'
import { Alert, AppText, Button } from './ui'

const MY_PHOTO = '/api/student/photo'
const myFormKey = ['info-form', 'mine']

/**
 * Fotoğrafı yetkili istekle uygulamanın önbelleğine indirip dosya adresini verir (5.6). Fotoğrafın herkese açık bir
 * adresi yoktur. uploadedAt anahtarın parçasıdır: fotoğraf değişince yenisi indirilir.
 */
function usePhotoUri(path: string, uploadedAt: string | null | undefined): string | null {
  const query = useQuery({
    queryKey: ['photo', path, uploadedAt],
    queryFn: () => infoFormsApi.downloadPhoto(path, uploadedAt!),
    enabled: Boolean(uploadedAt),
    staleTime: Infinity,
  })
  return uploadedAt ? (query.data ?? null) : null
}

function PhotoFrame({ uri, label }: { uri: string | null; label: string }) {
  return uri ? (
    <Image source={{ uri }} style={styles.photo} accessibilityLabel={label} testID="photo-image" />
  ) : (
    <View style={styles.placeholder}>
      <AppText style={styles.muted}>Fotoğraf yüklenmedi</AppText>
    </View>
  )
}

/** Seçilen ya da çekilen görüntünün türü: seçicinin bildirdiği, yoksa dosya adından. */
function mimeOf(asset: ImagePicker.ImagePickerAsset): string {
  if (asset.mimeType) return asset.mimeType
  return /\.png$/i.test(asset.uri) ? 'image/png' : 'image/jpeg'
}

/**
 * Öğrencinin fotoğrafı (5.6; web'deki StudentPhotoCard): galeriden seçme ya da kameradan çekme (kare değil, vesikalık
 * oranında kırpılır). Fotoğraf formun "Kaydet"inden bağımsız, seçildiği anda yüklenir.
 */
export function StudentPhotoSection({ uploadedAt }: { uploadedAt: string | null | undefined }) {
  const queryClient = useQueryClient()
  const uri = usePhotoUri(MY_PHOTO, uploadedAt)
  const [localError, setLocalError] = useState<string | null>(null)

  const setUploadedAt = (value: string | null) =>
    queryClient.setQueryData<InfoFormResponse>(myFormKey, (current) => (current ? { ...current, photoUploadedAt: value } : current))

  const upload = useMutation({
    mutationFn: (photo: { uri: string; mimeType: string }) => infoFormsApi.uploadPhoto(photo),
    onSuccess: (info) => setUploadedAt(info.uploadedAt),
  })
  const remove = useMutation({
    mutationFn: () => infoFormsApi.removePhoto(),
    onSuccess: () => setUploadedAt(null),
  })

  const pick = async (source: 'library' | 'camera') => {
    setLocalError(null)
    if (source === 'camera') {
      const permission = await ImagePicker.requestCameraPermissionsAsync()
      if (!permission.granted) {
        setLocalError('Kamera izni verilmedi. Telefonun ayarlarından izin verin ya da galeriden seçin.')
        return
      }
    }
    const options: ImagePicker.ImagePickerOptions = { mediaTypes: ['images'], allowsEditing: true, aspect: [3, 4], quality: 0.8 }
    const result = source === 'camera' ? await ImagePicker.launchCameraAsync(options) : await ImagePicker.launchImageLibraryAsync(options)
    const asset = result.canceled ? undefined : result.assets[0]
    if (!asset) return
    const mimeType = mimeOf(asset)
    // Boyut seçicinin bildirdiği kadarıyla önden denetlenir; asıl denetim sunucuda (dosya içeriğinden)
    const error = photoFileError({ type: mimeType, size: asset.fileSize ?? 1 })
    if (error) {
      setLocalError(error)
      return
    }
    upload.mutate({ uri: asset.uri, mimeType })
  }

  return (
    <Card title="Fotoğraf">
      <View style={styles.row}>
        <PhotoFrame uri={uri} label="Fotoğrafınız" />
        <View style={styles.actions}>
          <AppText style={styles.muted}>
            Vesikalık bir fotoğraf ekleyin (JPG veya PNG, en fazla 2 MB). Fotoğrafınızı yalnızca siz, danışmanınız ve bölüm
            başkanınız görebilir.
          </AppText>
          <Button title="Galeriden seç" small variant="secondary" onPress={() => void pick('library')} loading={upload.isPending} />
          <Button title="Kameradan çek" small variant="secondary" onPress={() => void pick('camera')} disabled={upload.isPending} />
          {uploadedAt ? (
            <Button title="Fotoğrafı kaldır" small variant="secondary" onPress={() => remove.mutate()} loading={remove.isPending} />
          ) : null}
        </View>
      </View>
      {localError ? <Alert>{localError}</Alert> : null}
      {upload.isError ? <Alert>{errorText(upload.error, 'Fotoğraf yüklenemedi.')}</Alert> : null}
      {remove.isError ? <Alert>{errorText(remove.error, 'Fotoğraf kaldırılamadı.')}</Alert> : null}
      {upload.isSuccess && !localError ? <Alert variant="info">Fotoğrafınız kaydedildi.</Alert> : null}
    </Card>
  )
}

/** Salt okunur fotoğraf (danışman, bilgi formu bölümünde). */
export function StudentPhotoView({ studentId, uploadedAt }: { studentId: number; uploadedAt: string | null | undefined }) {
  const uri = usePhotoUri(`/api/students/${studentId}/photo`, uploadedAt)
  if (!uploadedAt) return null
  return <PhotoFrame uri={uri} label="Öğrencinin fotoğrafı" />
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', gap: spacing.md, alignItems: 'flex-start' },
  actions: { flex: 1, gap: spacing.sm },
  photo: { width: 96, height: 128, borderRadius: radii.md, borderWidth: 1, borderColor: colors.border },
  placeholder: {
    width: 96,
    height: 128,
    borderRadius: radii.md,
    borderWidth: 1,
    borderStyle: 'dashed',
    borderColor: colors.borderInput,
    alignItems: 'center',
    justifyContent: 'center',
    padding: spacing.xs,
  },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted, textAlign: 'left' },
})
