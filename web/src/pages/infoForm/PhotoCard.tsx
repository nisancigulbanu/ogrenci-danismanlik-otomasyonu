import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { infoFormsApi } from '../../api/infoForms'
import type { InfoFormResponse } from '../../api/types'
import { Alert } from '../../components/Alert'
import { KvkkNote } from '../../components/KvkkNote'
import { Avatar } from '../../components/Avatar'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Dialog } from '../../components/Dialog'
import { FileDropZone } from '../../components/FileDropZone'
import { photoFileError } from '../../lib/photo'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './Photo.module.css'
import { usePhotoUrl } from './usePhotoUrl'

const MY_PHOTO = '/api/student/photo'
const myFormKey = ['info-form', 'mine']

/** Fotoğraf varsa yuvarlak fotoğraf, yoksa baş harfler (öğrenci detayının başlığı). */
export function PhotoOrAvatar({ path, uploadedAt, name, size }: { path: string; uploadedAt: string | null | undefined; name: string; size: number }) {
  const url = usePhotoUrl(path, uploadedAt)
  if (!url) return <Avatar name={name} size={size} />
  return <img src={url} alt={`${name} fotoğrafı`} className={styles.photo} style={{ width: size, height: size }} />
}

/** Vesikalık boyutta fotoğraf ya da "fotoğraf yok" kutusu. */
function PhotoFrame({ url, alt }: { url: string | null; alt: string }) {
  return url ? <img src={url} alt={alt} className={styles.large} /> : <div className={styles.placeholder}>Fotoğraf yüklenmedi</div>
}

/**
 * Bilgi formunda fotoğraf (5.6): dosyadan yükleme ya da kameradan çekme. Fotoğraf formun "Kaydet"inden bağımsız,
 * seçildiği anda yüklenir. Tür ve boyut önce burada, asıl olarak sunucuda (dosya içeriğinden) denetlenir.
 */
export function StudentPhotoCard({ uploadedAt }: { uploadedAt: string | null | undefined }) {
  const queryClient = useQueryClient()
  const url = usePhotoUrl(MY_PHOTO, uploadedAt)
  const [localError, setLocalError] = useState<string | null>(null)
  const [camera, setCamera] = useState(false)
  const cameraSupported = typeof navigator !== 'undefined' && Boolean(navigator.mediaDevices?.getUserMedia)

  const setUploadedAt = (value: string | null) =>
    queryClient.setQueryData<InfoFormResponse>(myFormKey, (current) => (current ? { ...current, photoUploadedAt: value } : current))

  const upload = useMutation({
    mutationFn: (file: Blob) => infoFormsApi.uploadPhoto(file),
    onSuccess: (info) => setUploadedAt(info.uploadedAt),
  })
  const remove = useMutation({
    mutationFn: () => infoFormsApi.removePhoto(),
    onSuccess: () => setUploadedAt(null),
  })

  const send = (file: Blob) => {
    const error = photoFileError(file)
    setLocalError(error)
    if (!error) upload.mutate(file)
  }

  return (
    <Card title="Fotoğraf">
      <div className={styles.card}>
        <PhotoFrame url={url} alt="Fotoğrafınız" />
        <div className={styles.actions}>
          <p className={styles.note}>
            Vesikalık bir fotoğraf yükleyin (JPG veya PNG, en fazla 2 MB). Fotoğrafınızı yalnızca siz, danışmanınız ve
            bölüm başkanınız görebilir. Fotoğraf seçildiği anda kaydedilir.
          </p>
          <div aria-live="polite">
            {localError ? <Alert>{localError}</Alert> : null}
            {upload.isError ? <Alert>{errorText(upload.error, 'Fotoğraf yüklenemedi.')}</Alert> : null}
            {remove.isError ? <Alert>{errorText(remove.error, 'Fotoğraf kaldırılamadı.')}</Alert> : null}
            {upload.isSuccess && !localError ? <Alert variant="info">Fotoğrafınız kaydedildi.</Alert> : null}
          </div>
          <FileDropZone accept="image/jpeg,image/png" hint="JPG veya PNG, en fazla 2 MB" disabled={upload.isPending} onFile={send} />
          <KvkkNote>Fotoğrafınızı yalnızca siz, danışmanınız ve bölüm başkanı görür; herkese açık bir adresten sunulmaz.</KvkkNote>
          <div className={styles.buttons}>
            {cameraSupported ? (
              <Button type="button" variant="secondary" onClick={() => setCamera(true)} disabled={upload.isPending}>
                Kameradan çek
              </Button>
            ) : null}
            {uploadedAt ? (
              <Button type="button" variant="secondary" onClick={() => remove.mutate()} loading={remove.isPending}>
                Fotoğrafı kaldır
              </Button>
            ) : null}
          </div>
        </div>
      </div>
      {camera ? (
        <CameraDialog
          onClose={() => setCamera(false)}
          onCapture={(blob) => {
            setCamera(false)
            send(blob)
          }}
        />
      ) : null}
    </Card>
  )
}

/** Kameradan çekim: önizleme, "Çek", sonra "Kullan" / "Tekrar çek". Pencere kapanınca kamera hemen kapatılır. */
function CameraDialog({ onClose, onCapture }: { onClose: () => void; onCapture: (blob: Blob) => void }) {
  const videoRef = useRef<HTMLVideoElement>(null)
  const streamRef = useRef<MediaStream | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [shot, setShot] = useState<{ blob: Blob; url: string } | null>(null)

  useEffect(() => {
    let cancelled = false
    navigator.mediaDevices
      .getUserMedia({ video: { facingMode: 'user' }, audio: false })
      .then((s) => {
        if (cancelled) {
          s.getTracks().forEach((t) => t.stop())
          return
        }
        streamRef.current = s
        if (videoRef.current) videoRef.current.srcObject = s
      })
      .catch(() => setError('Kameraya erişilemedi. Tarayıcıda kamera iznini verin ya da fotoğrafı dosyadan yükleyin.'))
    return () => {
      cancelled = true
      streamRef.current?.getTracks().forEach((t) => t.stop())
      streamRef.current = null
    }
  }, [])

  // "Tekrar çek" sonrası video öğesi yeniden oluşur; açık kamera akışı ona yeniden bağlanır
  useEffect(() => {
    if (!shot && videoRef.current && streamRef.current) videoRef.current.srcObject = streamRef.current
  }, [shot])

  useEffect(() => () => {
    if (shot) URL.revokeObjectURL(shot.url)
  }, [shot])

  const capture = () => {
    const video = videoRef.current
    if (!video || !video.videoWidth) return
    // En fazla 800 px genişlik: vesikalık için yeterli, dosya 2 MB'ın çok altında kalır
    const scale = Math.min(1, 800 / video.videoWidth)
    const canvas = document.createElement('canvas')
    canvas.width = Math.round(video.videoWidth * scale)
    canvas.height = Math.round(video.videoHeight * scale)
    canvas.getContext('2d')?.drawImage(video, 0, 0, canvas.width, canvas.height)
    canvas.toBlob((blob) => blob && setShot({ blob, url: URL.createObjectURL(blob) }), 'image/jpeg', 0.85)
  }

  return (
    <Dialog title="Kameradan fotoğraf çek" onClose={onClose}>
      <div className={styles.camera}>
        {error ? <Alert>{error}</Alert> : null}
        {shot ? (
          <img src={shot.url} alt="Çekilen fotoğraf" className={styles.video} />
        ) : (
          <video ref={videoRef} className={styles.video} autoPlay playsInline muted aria-label="Kamera önizlemesi" />
        )}
        <div className={styles.cameraActions}>
          <Button type="button" variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          {shot ? (
            <>
              <Button type="button" variant="secondary" onClick={() => setShot(null)}>
                Tekrar çek
              </Button>
              <Button type="button" onClick={() => onCapture(shot.blob)}>
                Bu fotoğrafı kullan
              </Button>
            </>
          ) : (
            <Button type="button" onClick={capture} disabled={Boolean(error)}>
              Çek
            </Button>
          )}
        </div>
      </div>
    </Dialog>
  )
}

/** Salt okunur fotoğraf (danışman ve bölüm başkanı, bilgi formu kartında). */
export function StudentPhotoView({ studentId, uploadedAt, name }: { studentId: number; uploadedAt: string | null | undefined; name: string }) {
  const url = usePhotoUrl(`/api/students/${studentId}/photo`, uploadedAt)
  return <PhotoFrame url={url} alt={`${name} fotoğrafı`} />
}
