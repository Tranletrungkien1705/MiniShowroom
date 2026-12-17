import React, { useEffect, useState } from 'react'
import { api, fmtMoney } from '../api'
import { Badge, ConfirmModal, Field, Flash, InlineShowroomMediaBlock, Modal, Pagination, buildShowroomSvgDataUrl, loadShowroomMediaBundle, resolveShowroomThumb, saveShowroomMediaBundle, splitShowroomMediaUrls } from '../components/Common'
import { VinaAvatar, VinaImageUploader } from '../vinacore-ui/components/VinaImageUploader.jsx'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function ModelsPage({ orgVersion, notify }) {
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [q, setQ] = useState('')
  const [fuelType, setFuelType] = useState('')
  const [modalModel, setModalModel] = useState(null) // null | {} (create) | model (edit)
  const [deleteTarget, setDeleteTarget] = useState(null)
  const [err, setErr] = useState('')

  const load = async (targetPage = page, targetSize = pageSize) => {
    setErr('')
    try {
      const r = await api.models(false, { q, fuelType, page: targetPage, pageSize: targetSize })
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? targetPage)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { load(page, pageSize) }, [page, pageSize, fuelType, orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Danh mục Mẫu xe & Giá niêm yết Showroom',
      subtitle: `Trang ${page}/${totalPages} · Tổng ${total} mẫu xe`,
      columns: ['Mã xe', 'Tên mẫu xe', 'Phiên bản', 'Phân khúc', 'Nhiên liệu', 'Đời / Chỗ', 'Giá niêm yết (gồm VAT)', 'Giá vốn', 'Trạng thái'],
      rows: rows.map(m => [m.code, m.name, m.variant || '—', m.segment || '—', m.fuelType || '—', `${m.modelYear || '—'} / ${m.seats || '—'}`, m.listPrice, m.costPrice || 0, m.isActive ? 'Đang bán' : 'Ngừng bán'])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-MauXe-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-MauXe-${today}.pdf` })
    }
  }, [rows, page, totalPages, total])

  const handleToggle = async (m) => {
    try {
      const res = await api.toggleModel(m.id)
      notify(true, res.data.msg)
      load(page, pageSize)
    } catch (e) { notify(false, e.message) }
  }

  const handleDelete = async () => {
    if (!deleteTarget) return
    try {
      const res = await api.deleteModel(deleteTarget.id)
      notify(true, res.data.msg)
      setDeleteTarget(null)
      load(page, pageSize)
    } catch (e) {
      notify(false, e.message)
      setDeleteTarget(null)
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Danh mục Mẫu xe</h1>
        <div className="sp" />
        <select style={{ maxWidth: 150 }} value={fuelType} onChange={e => { setPage(1); setFuelType(e.target.value) }}>
          <option value="">Tất cả nhiên liệu</option>
          <option value="Xăng">Xăng</option>
          <option value="Dầu">Dầu</option>
          <option value="Hybrid">Hybrid</option>
          <option value="Điện">Điện (BEV 0% LPTB)</option>
        </select>
        <input style={{ maxWidth: 220 }} placeholder="Tìm mã / tên / phân khúc…" value={q}
          onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
        <button className="btn ghost sm" onClick={() => { setPage(1); load(1, pageSize) }}>Tìm</button>
        <button className="btn sm" onClick={() => setModalModel({})}>+ Thêm mẫu xe</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Ảnh</th>
              <th>Mã</th>
              <th>Tên mẫu xe</th>
              <th>Phiên bản</th>
              <th>Nhiên liệu</th>
              <th>Đời / Chỗ</th>
              <th className="right">Giá niêm yết (gồm VAT)</th>
              <th className="right">Giá vốn</th>
              <th>Trạng thái</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(m => {
              const saved = loadShowroomMediaBundle(`model:${m.id || m.code}`)
              const thumbSrc = resolveShowroomThumb(m.imageUrl || saved.images, { title: m.name, code: m.code, subtitle: m.variant || m.segment || 'Mẫu xe', kind: 'vehicle' })
              return (
              <tr key={m.id}>
                <td>
                  <img
                    src={thumbSrc}
                    alt={m.name}
                    style={{ width: 52, height: 36, objectFit: 'cover', borderRadius: 6, border: '1px solid var(--border)', display: 'block', background: '#f8fafc' }}
                    onError={(e) => { e.currentTarget.onerror = null; e.currentTarget.src = buildShowroomSvgDataUrl({ title: m.name, code: m.code, kind: 'vehicle' }) }}
                  />
                </td>
                <td><strong>{m.code}</strong></td>
                <td>{m.name} <div className="muted" style={{ fontSize: 11.5 }}>{m.segment || '—'}</div></td>
                <td>{m.variant || '—'}</td>
                <td>{m.fuelType || '—'}</td>
                <td>{m.modelYear || '—'} / {m.seats || '—'} chỗ</td>
                <td className="right"><strong>{fmtMoney(m.listPrice)}</strong></td>
                <td className="right">{m.costPrice > 0 ? fmtMoney(m.costPrice) : '—'}</td>
                <td><Badge text={m.isActive ? 'Đang bán' : 'Ngừng bán'} css={m.isActive ? 'success' : 'secondary'} /></td>
                <td className="right">
                  <div className="actions">
                    <button className="btn teal xs" onClick={() => api.exportModelQuotePdf(m.id, m.code).catch(e => notify(false, e.message))}>
                      Báo giá (.pdf)
                    </button>
                    <button className="btn gray xs" onClick={() => setModalModel(m)}>Sửa</button>
                    <button className="btn ghost xs" onClick={() => handleToggle(m)}>{m.isActive ? 'Tạm ngừng' : 'Mở bán'}</button>
                    <button className="btn danger xs" onClick={() => setDeleteTarget(m)}>Xóa</button>
                  </div>
                </td>
              </tr>
            )})}
            {rows.length === 0 && <tr><td colSpan={10} className="muted" style={{ padding: 20 }}>Chưa có mẫu xe phù hợp.</td></tr>}
          </tbody>
        </table>
      </div>

      <Pagination
        page={page}
        pageSize={pageSize}
        total={total}
        totalPages={totalPages}
        onPageChange={p => setPage(p)}
        onPageSizeChange={sz => { setPage(1); setPageSize(sz) }}
      />

      {modalModel !== null && (
        <ModelFormModal
          initial={modalModel}
          onClose={() => setModalModel(null)}
          onSaved={msg => { setModalModel(null); notify(true, msg); load(page, pageSize) }}
        />
      )}

      {deleteTarget && (
        <ConfirmModal
          title="Xác nhận xóa mẫu xe"
          message={`Bạn có chắc muốn xóa mẫu xe "${deleteTarget.name} (${deleteTarget.code})"?`}
          onCancel={() => setDeleteTarget(null)}
          onConfirm={handleDelete}
        />
      )}
    </>
  )
}

function ModelFormModal({ initial, onClose, onSaved }) {
  const isEdit = Boolean(initial?.id)
  const [f, setF] = useState({
    name: initial?.name || '',
    code: initial?.code || '',
    variant: initial?.variant || '',
    listPrice: initial?.listPrice ?? 0,
    taxBasePrice: initial?.taxBasePrice ?? 0,
    costPrice: initial?.costPrice ?? 0,
    color: initial?.color || '',
    modelYear: initial?.modelYear ?? 2026,
    fuelType: initial?.fuelType || 'Xăng',
    seats: initial?.seats ?? 5,
    segment: initial?.segment || '',
    warrantyMonths: initial?.warrantyMonths ?? 60,
    isActive: initial?.isActive ?? true,
    imageUrl: initial?.imageUrl || ''
  })
  const [mediaBundle, setMediaBundle] = useState(() => loadShowroomMediaBundle(`model:${initial?.id || initial?.code || 'new'}`))
  const [err, setErr] = useState('')
  const up = (k, v) => setF({ ...f, [k]: v })

  const save = async (e) => {
    e.preventDefault()
    if (!f.name.trim()) { setErr('Vui lòng nhập tên mẫu xe.'); return }
    try {
      const payload = {
        ...f,
        listPrice: Number(f.listPrice) || 0,
        taxBasePrice: Number(f.taxBasePrice) || Number(f.listPrice) || 0,
        costPrice: Number(f.costPrice) || 0,
        modelYear: Number(f.modelYear) || null,
        seats: Number(f.seats) || null,
        warrantyMonths: Number(f.warrantyMonths) || 36
      }
      if (isEdit) {
        await api.updateModel(initial.id, payload)
        saveShowroomMediaBundle(`model:${initial.id || f.code}`, mediaBundle)
        onSaved('Đã cập nhật mẫu xe.')
      } else {
        await api.createModel(payload)
        saveShowroomMediaBundle(`model:${f.code || f.name}`, mediaBundle)
        onSaved('Đã thêm mẫu xe mới.')
      }
    } catch (ex) { setErr(ex.message) }
  }

  return (
    <Modal title={isEdit ? `Sửa mẫu xe ${initial.code}` : 'Thêm mẫu xe mới'} onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <form onSubmit={save}>
        <div className="row">
          <Field label="Tên mẫu xe *"><input value={f.name} onChange={e => up('name', e.target.value)} /></Field>
          <Field label="Mã xe"><input value={f.code} onChange={e => up('code', e.target.value)} placeholder="VD: TUC" /></Field>
        </div>
        <div className="row">
          <Field label="Phiên bản"><input value={f.variant} onChange={e => up('variant', e.target.value)} /></Field>
          <Field label="Nhiên liệu">
            <select value={f.fuelType} onChange={e => up('fuelType', e.target.value)}>
              <option value="Xăng">Xăng</option>
              <option value="Dầu">Dầu</option>
              <option value="Hybrid">Hybrid</option>
              <option value="Điện">Điện (BEV)</option>
            </select>
          </Field>
        </div>
        <div className="row">
          <Field label="Giá niêm yết (đã gồm VAT)"><input type="number" value={f.listPrice} onChange={e => up('listPrice', e.target.value)} /></Field>
          <Field label="Giá tính LPTB (Bộ TC)"><input type="number" value={f.taxBasePrice} onChange={e => up('taxBasePrice', e.target.value)} /></Field>
          <Field label="Giá vốn đại lý"><input type="number" value={f.costPrice} onChange={e => up('costPrice', e.target.value)} /></Field>
        </div>
        <div className="row">
          <Field label="Đời xe"><input type="number" value={f.modelYear} onChange={e => up('modelYear', e.target.value)} /></Field>
          <Field label="Số chỗ"><input type="number" value={f.seats} onChange={e => up('seats', e.target.value)} /></Field>
          <Field label="Phân khúc"><input value={f.segment} onChange={e => up('segment', e.target.value)} /></Field>
        </div>
        <div className="row">
          <Field label="Màu sắc"><input value={f.color} onChange={e => up('color', e.target.value)} /></Field>
          <Field label="Bảo hành (tháng)"><input type="number" value={f.warrantyMonths} onChange={e => up('warrantyMonths', e.target.value)} /></Field>
        </div>
        <VinaImageUploader
          label="Ảnh xe trưng bày"
          value={f.imageUrl}
          onChange={url => setF(prev => ({ ...prev, imageUrl: url }))}
          uploadEndpoint="/api/v1/media/upload"
          ownerType="showroom_car"
          ownerId={initial?.id || ''}
        />
        <InlineShowroomMediaBlock
          title={f.name || 'Mẫu xe'}
          heading="Thư viện Ảnh / Video lái thử / Brochure PDF Mẫu xe"
          fallbackMeta={{ title: f.name || 'Mẫu xe', code: f.code, subtitle: f.variant || 'Showroom 3S', kind: 'vehicle' }}
          bundle={{ ...mediaBundle, images: mediaBundle.images || f.imageUrl }}
          onChange={(next) => {
            setMediaBundle(next)
            if (!f.imageUrl && next.images) {
              const firstImg = splitShowroomMediaUrls(next.images)[0] || ''
              if (firstImg) setF(prev => ({ ...prev, imageUrl: firstImg }))
            }
          }}
        />
        <div style={{ marginTop: 14 }} className="actions">
          <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
          <button type="submit" className="btn sm">{isEdit ? 'Lưu thay đổi' : 'Thêm mẫu xe'}</button>
        </div>
      </form>
    </Modal>
  )
}
