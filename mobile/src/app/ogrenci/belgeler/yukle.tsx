import * as DocumentPicker from 'expo-document-picker'
import { router, useLocalSearchParams } from 'expo-router'
import { X } from 'lucide-react-native'
import { useRef, useState } from 'react'
import { Pressable, StyleSheet, View } from 'react-native'
import { UploadAbortedError } from '../../../api/client'
import { documentsApi, type PickedFile } from '../../../api/documents'
import type { DocumentType } from '../../../api/types'
import { paths } from '../../../auth/paths'
import { Card, ChipGroup, ProgressBar } from '../../../components/kit'
import { Alert, AppText, Button, Screen, TextField } from '../../../components/ui'
import { errorText, useDocumentMutation } from '../../../hooks/mutations'
import { ACCEPTED_MIME_TYPES, checkFile, DESCRIPTION_MAX, documentTypeLabels, fileKindLabel, formatFileSize } from '../../../lib/documents'
import { colors, fontSizes, radii, spacing } from '../../../theme'

const typeOptions = (Object.keys(documentTypeLabels) as DocumentType[]).map((t) => ({ value: t, label: documentTypeLabels[t] }))

/** Uzantıdan MIME türü (seçici türü vermezse). Sunucu dosya imzasını ayrıca denetler. */
function mimeFromName(name: string): string {
  const lower = name.toLowerCase()
  if (lower.endsWith('.pdf')) return 'application/pdf'
  if (lower.endsWith('.png')) return 'image/png'
  return 'image/jpeg'
}

/**
 * Belge yükleme (tasarım 14, rapor Senaryo 4). Dosya telefondaki dosya seçiciden seçilir; uzantı ve boyut burada ön
 * kontrol edilir, asıl denetim (dosya imzası dahil) sunucudadır. "yerine" parametresiyle, düzeltme istenen belgenin
 * yeni sürümü gönderilir (tür kilitli, danışman notu gösterilir).
 */
export default function UploadDocument() {
  const params = useLocalSearchParams<{ yerine?: string; tur?: string; ad?: string; not?: string }>()
  const replacesId = params.yerine ? Number(params.yerine) : null
  const replacing = replacesId !== null && Number.isInteger(replacesId) && replacesId > 0
  const initialType = params.tur && params.tur in documentTypeLabels ? (params.tur as DocumentType) : 'Internship'

  const [type, setType] = useState<DocumentType>(initialType)
  const [description, setDescription] = useState('')
  const [file, setFile] = useState<PickedFile | null>(null)
  const [progress, setProgress] = useState(0)
  const [errors, setErrors] = useState<{ file?: string; description?: string }>({})
  const abortRef = useRef<AbortController | null>(null)

  const upload = useDocumentMutation(
    (selected: PickedFile) => {
      abortRef.current = new AbortController()
      return documentsApi.upload(
        { file: selected, type, description: description.trim() || null, replacesDocumentId: replacing ? replacesId : null },
        { onProgress: setProgress, signal: abortRef.current.signal },
      )
    },
    () => router.dismissTo({ pathname: paths.studentDocuments, params: { gonderildi: '1' } }),
  )

  const pick = async () => {
    upload.reset()
    setProgress(0)
    const result = await DocumentPicker.getDocumentAsync({ type: ACCEPTED_MIME_TYPES, copyToCacheDirectory: true, multiple: false })
    if (result.canceled || result.assets.length === 0) return
    const asset = result.assets[0]
    // Boyutu vermeyen sağlayıcıda istemci yalnızca uzantıyı denetler; boyut sınırını sunucu kesin olarak uygular
    const error = checkFile({ name: asset.name, size: asset.size ?? 1 })
    setErrors((e) => ({ ...e, file: error ?? undefined }))
    setFile(error ? null : { uri: asset.uri, name: asset.name, size: asset.size ?? 0, mimeType: asset.mimeType ?? mimeFromName(asset.name) })
  }

  const submit = () => {
    const next: typeof errors = {}
    if (!file) next.file = 'Göndermek için bir dosya seçin.'
    if (type === 'Other' && !description.trim()) next.description = '"Diğer" türü için belgenin ne olduğunu yazın.'
    setErrors(next)
    if (next.file || next.description || !file) return
    upload.mutate(file)
  }

  const cancelOrRemove = () => {
    if (upload.isPending) abortRef.current?.abort()
    setFile(null)
    setProgress(0)
    upload.reset()
  }

  const uploadError = upload.isError && !(upload.error instanceof UploadAbortedError) ? upload.error : null
  const isOther = type === 'Other'

  return (
    <Screen inTabs>
      <Card title={replacing ? 'Düzeltilmiş sürümü yükle' : 'Yeni belge yükle'}>
        {replacing ? (
          <Alert variant="info">
            "{params.ad}" belgesinin düzeltilmiş sürümünü gönderiyorsunuz.{params.not ? ` Danışman notu: ${params.not}` : ''}
          </Alert>
        ) : null}
        {uploadError ? <Alert>{errorText(uploadError, 'Belge gönderilemedi. Lütfen tekrar deneyin.')}</Alert> : null}

        <ChipGroup
          label="Belge türü"
          options={typeOptions}
          value={type}
          disabled={replacing || upload.isPending}
          onChange={(value) => {
            setType(value)
            setErrors((e) => ({ ...e, description: undefined }))
          }}
        />
        <TextField
          label={isOther ? 'Açıklama' : 'Açıklama (isteğe bağlı)'}
          placeholder="ör. Yaz stajı kabul yazısı"
          maxLength={DESCRIPTION_MAX}
          value={description}
          editable={!upload.isPending}
          onChangeText={(text) => {
            setDescription(text)
            setErrors((e) => ({ ...e, description: undefined }))
          }}
          error={errors.description}
        />
        {isOther ? <AppText style={styles.muted}>Danışmanınız belgenin ne olduğunu anlayabilsin diye zorunlu.</AppText> : null}

        <Button title={file ? 'Başka dosya seç' : 'Dosya seç'} variant="secondary" onPress={() => void pick()} disabled={upload.isPending} />
        <AppText style={styles.muted}>PDF, JPG veya PNG · en fazla 10 MB</AppText>
        {errors.file ? (
          <AppText style={styles.error} accessibilityRole="alert">
            {errors.file}
          </AppText>
        ) : null}

        {file ? (
          <View style={styles.selected}>
            <View style={styles.kind}>
              <AppText weight="semibold" style={styles.kindText}>
                {fileKindLabel(file.name)}
              </AppText>
            </View>
            <View style={styles.flex}>
              <AppText weight="semibold" numberOfLines={2}>
                {file.name}
              </AppText>
              <AppText style={styles.muted}>
                {file.size > 0 ? formatFileSize(file.size) : ''}
                {upload.isPending ? ` · %${progress}` : ''}
              </AppText>
              {upload.isPending ? <ProgressBar percent={progress} label="Yükleme" /> : null}
            </View>
            <Pressable
              accessibilityRole="button"
              accessibilityLabel={upload.isPending ? 'Yüklemeyi iptal et' : 'Dosyayı kaldır'}
              onPress={cancelOrRemove}
              hitSlop={8}
              style={styles.remove}
            >
              <X size={20} color={colors.textMuted} />
            </Pressable>
          </View>
        ) : null}

        <Button title="Danışmana gönder" onPress={submit} loading={upload.isPending} />
      </Card>
    </Screen>
  )
}

const styles = StyleSheet.create({
  flex: { flex: 1, gap: 2 },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  error: { color: colors.warning, fontSize: fontSizes.sm },
  selected: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.md,
    padding: spacing.md,
    borderRadius: radii.md,
    borderWidth: 1,
    borderColor: colors.border,
  },
  kind: { width: 44, height: 44, borderRadius: radii.md, backgroundColor: colors.primarySoft, alignItems: 'center', justifyContent: 'center' },
  kindText: { fontSize: fontSizes.xs, color: colors.primary },
  remove: { width: 44, height: 44, alignItems: 'center', justifyContent: 'center' },
})
