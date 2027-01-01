import { ShowroomPending } from '../components/showroomMotion.jsx'
import React, { useCallback, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash, loadShowroomMediaBundle, saveShowroomMediaBundle, uploadShowroomMediaFile } from '../components/Common'
import CrossAppDiagram from '../components/CrossAppDiagram'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

// 8 extended 3S showroom PDI items merged seamlessly with backend's 12 core PDI items = 20 items
const EXTENDED_PDI_ITEMS = [
  { code: 'PDI-13', group: 'Ngoại thất 3S', title: 'Kiểm tra độ kín khe cửa, nắp capo & cốp sau', checked: false, note: '' },
  { code: 'PDI-14', group: 'Lốp & Phanh', title: 'Đo áp suất 4 lốp + lốp dự phòng & bộ đồ nghề theo xe', checked: false, note: '' },
  { code: 'PDI-15', group: 'Điện & ADAS', title: 'Hiệu chuẩn Camera 360, cảm biến áp suất lốp TPMS & radar', checked: false, note: '' },
  { code: 'PDI-16', group: 'Khoang máy', title: 'Kiểm tra mức dầu động cơ, nước làm mát & nước rửa kính', checked: false, note: '' },
  { code: 'PDI-17', group: 'Nội thất', title: 'Kiểm tra ghế da, điều hòa đa vùng & hệ thống giải trí AVN', checked: false, note: '' },
  { code: 'PDI-18', group: 'Chìa khóa', title: 'Kiểm tra đủ 2 chìa khóa thông minh SmartKey & mã PIN', checked: false, note: '' },
  { code: 'PDI-19', group: 'Hồ sơ 3S', title: 'Đối chiếu sổ bảo hành, sách HDSD & phiếu kiểm tra xuất xưởng', checked: false, note: '' },
  { code: 'PDI-20', group: 'Vệ sinh', title: 'Rửa xe, khử mùi khoang nội thất & dán tem lễ giao xe', checked: false, note: '' }
]

const PHOTO_SLOTS = [
  { key: 'frontLeft', label: 'Góc trước trái 45°' },
  { key: 'rearRight', label: 'Góc sau phải 45°' },
  { key: 'odoDash', label: 'Bảng đồng hồ ODO & VIN' },
  { key: 'handoverKey', label: 'Lễ trao chìa khóa & Khách hàng' }
]

function normalizePdi20(items = []) {
  const existing = Array.isArray(items) ? items : []
  if (existing.length >= 20) return existing
  const codes = new Set(existing.map(x => x.code))
  const merged = [...existing]
  for (const ext of EXTENDED_PDI_ITEMS) {
    if (!codes.has(ext.code) && merged.length < 20) {
      merged.push({ ...ext })
    }
  }
  return merged
}

export default function HandoverDetailPage({ orgVersion, notify }) {
  const { dealId } = useParams()
  const navigate = useNavigate()

  const [tab, setTab] = useState('pdi')
  const [pipeline, setPipeline] = useState([])
  const [hc, setHc] = useState(null)
  const [accessories, setAccessories] = useState([])
  const [availVins, setAvailVins] = useState([])
  const [swapForm, setSwapForm] = useState({ newVin: '', reason: '' })
  const [showSwap, setShowSwap] = useState(false)
  const { dealId: photoDealId } = useParams()
  const [photos, setPhotos] = useState(() => loadShowroomMediaBundle(`handover:${photoDealId}`).slots || {})
  const [err, setErr] = useState('')
  const [saving, setSaving] = useState(false)

  const loadAll = useCallback(async () => {
    setErr('')
    try {
      const [pipeRes, hcRes, accRes] = await Promise.all([
        api.handovers().catch(() => ({ data: [] })),
        api.getHandover(dealId),
        api.mastersList('accessories', { page: 1, pageSize: 30 }).catch(() => ({ data: { items: [] } }))
      ])
      setPipeline(pipeRes.data || [])
      setAccessories(accRes.data?.items || [])
      const data = hcRes.data
      const items20 = normalizePdi20(data.pdiItems || [])
      setHc({
        ...data,
        pdiItems: items20,
        pdiPassedCount: items20.filter(x => x.checked).length,
        pdiTotalCount: items20.length
      })
      if (data?.deal?.modelId) {
        api.availableVehicles(data.deal.modelId).then(r => setAvailVins(r.data || [])).catch(() => {})
      }
    } catch (e) {
      setErr(e.message)
    }
  }, [dealId])

  useEffect(() => {
    loadAll()
  }, [loadAll, orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (!hc) return { title: 'Chi tiết Kiểm tra PDI & Bàn giao xe' }
    const payload = {
      title: `Biên bản Kiểm tra 20 hạng mục PDI & Bàn giao ${hc.deal.code}`,
      subtitle: `KH: ${hc.deal.buyerName} · Xe: ${hc.deal.modelName} · VIN: ${hc.deal.vin || 'Chưa gán'} · PDI ${hc.pdiPassedCount}/${hc.pdiTotalCount}`,
      columns: ['Mã', 'Nhóm kiểm tra', 'Hạng mục PDI 3S', 'Kết quả', 'Ghi chú KTV'],
      rows: (hc.pdiItems || []).map(it => [it.code, it.group, it.title, it.checked ? 'Đạt chuẩn 3S' : 'Chưa đạt', it.note || ''])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-PDI20-${hc.deal.code}-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-PDI20-${hc.deal.code}-${today}.pdf` })
    }
  }, [hc])

  const updateField = (k, v) => setHc(prev => ({ ...prev, [k]: v }))

  const togglePdi = (idx) => {
    setHc(prev => {
      const next = prev.pdiItems.map((item, i) => i === idx ? { ...item, checked: !item.checked } : item)
      return { ...prev, pdiItems: next, pdiPassedCount: next.filter(x => x.checked).length, pdiTotalCount: next.length }
    })
  }

  const checkAllPdi = (checked) => {
    setHc(prev => {
      const next = prev.pdiItems.map(item => ({ ...item, checked, note: checked ? (item.note || 'Đạt chuẩn 3S') : item.note }))
      return { ...prev, pdiItems: next, pdiPassedCount: checked ? next.length : 0, pdiTotalCount: next.length }
    })
  }

  const persistChecklist = async () => {
    const r = await api.saveHandover(hc.dealId, {
      vinVerified: hc.vinVerified,
      engineNoVerified: hc.engineNoVerified,
      chassisNoVerified: hc.chassisNoVerified,
      pdiItems: hc.pdiItems,
      pdiInspector: hc.pdiInspector,
      depositCleared: hc.depositCleared,
      bankDisbursementCleared: hc.bankDisbursementCleared,
      einvoiceNo: hc.einvoiceNo,
      einvoiceIssued: hc.einvoiceIssued,
      accessoriesVerified: hc.accessoriesVerified,
      accessoriesNote: hc.accessoriesNote,
      customerSignOffName: hc.customerSignOffName,
      handoverNotes: hc.handoverNotes
    })
    const items20 = normalizePdi20(r.data.handover?.pdiItems || hc.pdiItems)
    setHc({
      ...r.data.handover,
      pdiItems: items20,
      pdiPassedCount: items20.filter(x => x.checked).length,
      pdiTotalCount: items20.length
    })
    return r
  }

  const saveChecklist = async () => {
    if (!hc) return false
    setSaving(true)
    try {
      const r = await persistChecklist()
      notify(true, r.data.msg)
      return true
    } catch (e) {
      notify(false, e.message)
      return false
    } finally { setSaving(false) }
  }

  const completeDelivery = async () => {
    if (!hc) return
    setSaving(true)
    try {
      await persistChecklist()
      const r = await api.completeHandover(hc.dealId)
      notify(true, r.data.msg)
      loadAll()
    } catch (e) { notify(false, e.message) }
    finally { setSaving(false) }
  }

  const submitSwapVin = async (e) => {
    e.preventDefault()
    if (!hc) return
    try {
      const res = await api.swapDealVin(hc.dealId, swapForm.newVin, swapForm.reason, 'Kỹ thuật Showroom')
      notify(true, res.data.msg)
      setShowSwap(false)
      setSwapForm({ newVin: '', reason: '' })
      loadAll()
    } catch (ex) { notify(false, ex.message) }
  }

  const onPhotoUpload = async (slotKey, file) => {
    if (!file) return
    try {
      const { url } = await uploadShowroomMediaFile(file, `Bàn giao ${slotKey}`)
      const slots = { ...photos, [slotKey]: { url, name: file.name, at: new Date().toLocaleString('vi-VN') } }
      await saveShowroomMediaBundle(`handover:${photoDealId}`, { slots })
      setPhotos(slots)
    } catch (ex) { notify(false, ex.message) }
  }

  if (err && !hc) return <Flash msg={{ ok: false, text: err }} />
  if (!hc) return <ShowroomPending label="Đang tải hồ sơ Kiểm tra PDI & Bàn giao…" />

  const photoCount = Object.keys(photos).length

  return (
    <>
      <div className="card">
        <div className="fp-head" style={{ marginBottom: 0 }}>
          <div className="fp-head-left">
            <Link to="/handover" className="btn gray sm">← Danh sách Bàn giao</Link>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/handover">Bàn giao &amp; PDI</Link> / <strong>{hc.deal.code}</strong>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                <h1 style={{ margin: 0 }}>Giao xe {hc.deal.code} — {hc.deal.buyerName} ({hc.deal.modelName})</h1>
                <Badge text={hc.deal.statusText} css={hc.deal.statusCss} />
                <Badge text={`PDI ${hc.pdiPassedCount}/${hc.pdiTotalCount}`} css={hc.pdiPassedCount === hc.pdiTotalCount ? 'success' : 'warning'} />
              </div>
            </div>
          </div>
          <div className="actions">
            {pipeline.length > 1 && (
              <select
                style={{ maxWidth: 230 }}
                aria-label="Chuyển hồ sơ bàn giao"
                value={hc.dealId}
                onChange={e => navigate(`/handover/${e.target.value}`)}
              >
                {pipeline.map(p => (
                  <option key={p.dealId} value={p.dealId}>{p.dealCode} — {p.customerName}</option>
                ))}
              </select>
            )}
            <Link className="btn ghost sm" to={`/deals/${hc.dealId}`}>Mở Hồ sơ Deal →</Link>
            <button type="button" className="btn ghost sm" disabled={saving} onClick={saveChecklist}>Lưu nháp PDI</button>
            {hc.deal.status !== 2 && (
              <button type="button" className="btn sm" disabled={saving || hc.deal.status !== 1} onClick={completeDelivery}>
                Hoàn tất Giao xe
              </button>
            )}
          </div>
        </div>
      </div>

      {/* 4 KPI Cards */}
      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="v" style={{ color: hc.pdiPassedCount === hc.pdiTotalCount ? 'var(--success)' : 'var(--warning)' }}>
            {hc.pdiPassedCount}/{hc.pdiTotalCount}
          </div>
          <div className="l">Tiến độ Checklist PDI 3S</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 16 }}>{hc.deal.vin || 'Chưa gán VIN'}</div>
          <div className="l">Số máy: {hc.deal.engineNo || '—'} · Biển: {hc.deal.licensePlate || '—'}</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 18, color: hc.deal.remaining > 0 ? 'var(--danger)' : 'var(--success)' }}>
            {fmtMoney(hc.deal.remaining)}
          </div>
          <div className="l">Còn phải thu (Đã cọc {fmtMoney(hc.deal.depositAmount)})</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 16, color: hc.isReady ? 'var(--success)' : 'var(--warning)' }}>
            {hc.isReady ? 'Đạt điều kiện' : 'Còn cổng chặn'}
          </div>
          <div className="l">HĐĐT TT78: {hc.einvoiceNo || 'Chưa phát hành'}</div>
        </div>
      </div>

      {!hc.isReady && hc.blockingReasons?.length > 0 && (
        <div className="flash err">
          <strong>Cổng chặn giao xe (Guard):</strong> {hc.blockingReasons.join(' · ')}
        </div>
      )}

      {/* 3 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'pdi'} className={`fp-tab ${tab === 'pdi' ? 'active' : ''}`} onClick={() => setTab('pdi')}>
          1. Checklist 20 hạng mục PDI ({hc.pdiPassedCount}/{hc.pdiTotalCount})
        </button>
        <button type="button" role="tab" aria-selected={tab === 'signoff'} className={`fp-tab ${tab === 'signoff' ? 'active' : ''}`} onClick={() => setTab('signoff')}>
          2. Ảnh bàn giao &amp; Ký nhận ({photoCount}/4)
        </button>
        <button type="button" role="tab" aria-selected={tab === 'tt78'} className={`fp-tab ${tab === 'tt78' ? 'active' : ''}`} onClick={() => setTab('tt78')}>
          3. HĐĐT TT78 &amp; Hồ sơ
        </button>
      </div>

      {/* TAB 1: 20-ITEM PDI CHECKLIST */}
      {tab === 'pdi' && (
        <div className="card">
          <div className="grid-2" style={{ marginBottom: 14 }}>
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <div className="row" style={{ marginBottom: 6 }}>
                <h3 style={{ margin: 0, flex: 1 }}>Xác minh Định danh xe</h3>
                {hc.deal.status !== 2 && (
                  <button type="button" className="btn xs ghost" style={{ flex: 'none' }} onClick={() => setShowSwap(v => !v)}>
                    {showSwap ? 'Ẩn đổi VIN' : 'Đổi VIN nhanh'}
                  </button>
                )}
              </div>
              <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                <input type="checkbox" checked={hc.vinVerified} onChange={e => updateField('vinVerified', e.target.checked)} />
                Khớp số VIN ({hc.deal.vin || 'Chưa có'})
              </label>
              <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                <input type="checkbox" checked={hc.engineNoVerified} onChange={e => updateField('engineNoVerified', e.target.checked)} />
                Khớp số máy ({hc.deal.engineNo || '—'})
              </label>
              <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                <input type="checkbox" checked={hc.chassisNoVerified} onChange={e => updateField('chassisNoVerified', e.target.checked)} />
                Khớp số khung ({hc.deal.chassisNo || '—'})
              </label>
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>Kỹ thuật viên Trưởng &amp; Thao tác nhanh</h3>
              <Field label="KTV trưởng kiểm định PDI">
                <input value={hc.pdiInspector || ''} onChange={e => updateField('pdiInspector', e.target.value)} placeholder="VD: KTV Trưởng Hùng" />
              </Field>
              <div className="actions" style={{ justifyContent: 'flex-start', marginTop: 10 }}>
                <button type="button" className="btn sm" onClick={() => checkAllPdi(true)}>Đạt tất cả 20/20 PDI</button>
                <button type="button" className="btn gray sm" onClick={() => checkAllPdi(false)}>Bỏ chọn tất cả</button>
              </div>
            </div>
          </div>

          {showSwap && hc.deal.status !== 2 && (
            <form className="fp-box" onSubmit={submitSwapVin}>
              <h3 style={{ marginTop: 0 }}>Đổi VIN nhanh từ Kho ({availVins.length} xe khả dụng)</h3>
              <div className="row">
                <Field label="Chọn VIN sẵn kho">
                  <select value={swapForm.newVin} onChange={e => setSwapForm({ ...swapForm, newVin: e.target.value })}>
                    <option value="">-- Chọn hoặc nhập tay --</option>
                    {availVins.map(v => <option key={v.id} value={v.vin}>{v.vin} · {v.modelName} ({v.exteriorColor})</option>)}
                  </select>
                </Field>
                <Field label="Số VIN mới *"><input required value={swapForm.newVin} onChange={e => setSwapForm({ ...swapForm, newVin: e.target.value })} /></Field>
                <Field label="Lý do đổi VIN *"><input required value={swapForm.reason} onChange={e => setSwapForm({ ...swapForm, reason: e.target.value })} placeholder="Đổi xe theo màu / sẵn PDI..." /></Field>
              </div>
              <div className="actions" style={{ marginTop: 10 }}>
                <button type="button" className="btn gray xs" onClick={() => setShowSwap(false)}>Hủy</button>
                <button type="submit" className="btn warn xs">Xác nhận Đổi VIN</button>
              </div>
            </form>
          )}

          <div className="check-grid">
            {(hc.pdiItems || []).map((item, idx) => (
              <div key={item.code} className={`check-item ${item.checked ? 'checked' : ''}`} style={{ cursor: 'pointer' }} onClick={() => togglePdi(idx)}>
                <input type="checkbox" checked={item.checked} onChange={() => {}} />
                <div style={{ flex: 1 }}>
                  <div><strong>{item.code} · {item.group}:</strong> {item.title}</div>
                  {item.note && <div className="muted" style={{ fontSize: 11.5 }}>{item.note}</div>}
                </div>
              </div>
            ))}
          </div>

          <div className="actions" style={{ marginTop: 14 }}>
            <button type="button" className="btn ghost sm" disabled={saving} onClick={saveChecklist}>Lưu nháp Checklist PDI</button>
          </div>
        </div>
      )}

      {/* TAB 2: HANDOVER PHOTOS & CUSTOMER SIGN-OFF */}
      {tab === 'signoff' && (
        <div className="card">
          <div className="grid-2">
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>1. Kiểm đếm Phụ kiện &amp; Khách ký nhận</h3>
              <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                <input type="checkbox" checked={hc.accessoriesVerified} onChange={e => updateField('accessoriesVerified', e.target.checked)} />
                Đã kiểm đếm đủ phụ kiện 3S, 2 chìa khóa &amp; quà tặng
              </label>
              <Field label="Chi tiết phụ kiện bàn giao">
                <input value={hc.accessoriesNote || ''} onChange={e => updateField('accessoriesNote', e.target.value)} placeholder="Thảm sàn 6D, phim cách nhiệt, camera hành trình..." />
              </Field>
              <Field label="Thêm nhanh Gói Phụ kiện 3S">
                <select value="" onChange={e => {
                  const pkg = accessories.find(a => a.packageCode === e.target.value)
                  if (!pkg) return
                  const next = [hc.accessoriesNote, `${pkg.packageName} (${fmtMoney(pkg.retailPrice)})`].filter(Boolean).join(' · ')
                  updateField('accessoriesNote', next)
                }}>
                  <option value="">-- Chọn Gói phụ kiện 3S --</option>
                  {accessories.map(a => <option key={a.id} value={a.packageCode}>{a.packageCode} — {a.packageName} ({fmtMoney(a.retailPrice)})</option>)}
                </select>
              </Field>
              <Field label="Khách hàng ký nhận bàn giao *">
                <input value={hc.customerSignOffName || ''} onChange={e => updateField('customerSignOffName', e.target.value)} placeholder={hc.deal.buyerName || ''} />
              </Field>
              <Field label="Ghi chú biên bản bàn giao">
                <textarea rows={2} value={hc.handoverNotes || ''} onChange={e => updateField('handoverNotes', e.target.value)} placeholder="Tình trạng thân vỏ, mức nhiên liệu, ODO khi bàn giao..." />
              </Field>
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>2. Hồ sơ Ảnh Bàn giao 4 góc chuẩn 3S</h3>
              <div className="muted" style={{ fontSize: 12 }}>Tải ảnh chụp thực tế lúc bàn giao xe (hỗ trợ bấm vào ảnh để phóng to kiểm tra).</div>
              <div className="photo-grid">
                {PHOTO_SLOTS.map(slot => {
                  const p = photos[slot.key]
                  return (
                    <div key={slot.key} className="photo-slot">
                      {p ? (
                        <img src={p.url} alt={slot.label} data-zoomable="true" />
                      ) : (
                        <div className="muted" style={{ height: 115, display: 'grid', placeItems: 'center', fontSize: 12 }}>
                          Chưa tải ảnh
                        </div>
                      )}
                      <div style={{ fontSize: 12, fontWeight: 600, marginBottom: 4 }}>{slot.label}</div>
                      <input type="file" accept="image/*" style={{ fontSize: 11, padding: 4 }} onChange={e => onPhotoUpload(slot.key, e.target.files?.[0])} />
                      {p && <div className="muted" style={{ fontSize: 10.5, marginTop: 3 }}>Đã lưu lúc {p.at}</div>}
                    </div>
                  )
                })}
              </div>
            </div>
          </div>

          <div className="actions" style={{ marginTop: 14 }}>
            <button type="button" className="btn ghost sm" disabled={saving} onClick={saveChecklist}>Lưu nháp Ký nhận</button>
            {hc.deal.status !== 2 && (
              <button type="button" className="btn sm" disabled={saving || hc.deal.status !== 1} onClick={completeDelivery}>
                Xác nhận Hoàn tất Giao xe &amp; Kích hoạt Fleet
              </button>
            )}
          </div>
        </div>
      )}

      {/* TAB 3: TT78 E-INVOICE & HANDOVER DOSSIER */}
      {tab === 'tt78' && (
        <div className="card">
          <div className="grid-2" style={{ marginBottom: 14 }}>
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>Xác nhận Tài chính &amp; Phát hành HĐĐT TT78</h3>
              <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                <input type="checkbox" checked={hc.depositCleared} onChange={e => updateField('depositCleared', e.target.checked)} />
                Đã thu đủ cọc / tiền đối ứng
              </label>
              <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                <input type="checkbox" checked={hc.bankDisbursementCleared} onChange={e => updateField('bankDisbursementCleared', e.target.checked)} />
                {hc.deal.paymentMethod === 2 ? `Đã có bảo lãnh NH (${hc.deal.bankName})` : 'Thanh toán trực tiếp (Không vay NH)'}
              </label>
              <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                <input type="checkbox" checked={hc.einvoiceIssued} onChange={e => updateField('einvoiceIssued', e.target.checked)} />
                Đã phát hành Hóa đơn Điện tử TT78
              </label>
              <Field label="Số Hóa đơn Điện tử TT78">
                <input placeholder="VD: 0000128" value={hc.einvoiceNo || ''} onChange={e => updateField('einvoiceNo', e.target.value)} />
              </Field>
              <div className="actions" style={{ justifyContent: 'flex-start', marginTop: 10 }}>
                <button type="button" className="btn sm" disabled={saving} onClick={saveChecklist}>Lưu trạng thái HĐĐT</button>
                <button type="button" className="btn teal sm" onClick={() => api.exportDealProposalPdf(hc.dealId, hc.deal.code).catch(e => notify(false, e.message))}>
                  In Phiếu chốt Deal (.pdf)
                </button>
              </div>
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>Preview XML TT78 2.1.0 ({hc.einvoiceNo || hc.deal.code})</h3>
              <div className="muted" style={{ fontSize: 12, marginBottom: 8 }}>Cập nhật: {fmtDateTime(hc.updatedAt)}</div>
              <pre className="xml-box">{hc.einvoiceXmlPreview || 'Chưa sinh XML TT78 — tích chọn "Đã phát hành HĐĐT TT78" và nhấn Lưu.'}</pre>
            </div>
          </div>

          <CrossAppDiagram integrations={hc.integrations} deal={hc.deal} />
        </div>
      )}
    </>
  )
}
