import React, { useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { api } from '../api'
import { Badge, Flash } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function HandoverPage({ orgVersion }) {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const [pipeline, setPipeline] = useState([])
  const [q, setQ] = useState('')
  const [err, setErr] = useState('')
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    const qDeal = searchParams.get('dealId') || new URLSearchParams(window.location.hash.split('?')[1] || '').get('dealId')
    if (qDeal) {
      navigate(`/handover/${qDeal}`, { replace: true })
    }
  }, [searchParams, navigate])

  const loadPipeline = async () => {
    setLoading(true); setErr('')
    try {
      const r = await api.handovers()
      setPipeline(r.data || [])
    } catch (e) { setErr(e.message) }
    finally { setLoading(false) }
  }

  useEffect(() => {
    loadPipeline()
  }, [orgVersion])

  const filtered = pipeline.filter(p => {
    if (!q.trim()) return true
    const kw = q.trim().toLowerCase()
    return `${p.dealCode} ${p.customerName} ${p.modelName} ${p.vin || ''}`.toLowerCase().includes(kw)
  })

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Tiến độ Kiểm tra PDI & Bàn giao xe Showroom',
      subtitle: `Tổng ${filtered.length} hồ sơ bàn giao`,
      columns: ['Mã Deal', 'Khách hàng', 'Mẫu xe', 'Số VIN', 'Trạng thái', 'PDI Đạt', 'Điều kiện giao'],
      rows: filtered.map(p => [p.dealCode, p.customerName, p.modelName, p.vin || '—', p.statusText, `${p.pdiPassedCount}/${p.pdiTotalCount}`, p.isReady ? 'Đủ điều kiện' : 'Còn chờ'])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-BanGiaoPDI-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-BanGiaoPDI-${today}.pdf` })
    }
  }, [filtered])

  const readyCount = pipeline.filter(p => p.isReady).length
  const blockedCount = pipeline.filter(p => !p.isReady).length

  return (
    <div data-no-row-detail="true">
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Danh sách Kiểm tra PDI &amp; Bàn giao xe (Handover Pipeline)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>Bấm vào hồ sơ xe để mở trang Kiểm tra 20 hạng mục PDI, Ảnh bàn giao 4 góc &amp; HĐĐT TT78</div>
        </div>
        <div className="sp" />
        <input style={{ maxWidth: 230 }} placeholder="Tìm Deal, Khách hàng, Xe, VIN…" value={q} onChange={e => setQ(e.target.value)} />
        <button className="btn ghost sm" onClick={loadPipeline}>Làm mới</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="v">{pipeline.length}</div>
          <div className="l">Tổng hồ sơ bàn giao xe</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ color: 'var(--success)' }}>{readyCount}</div>
          <div className="l">Đủ điều kiện giao / Đã giao</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ color: blockedCount > 0 ? 'var(--warning)' : 'var(--success)' }}>{blockedCount}</div>
          <div className="l">Đang kiểm tra PDI / Chờ hoàn thiện</div>
        </div>
      </div>

      {loading ? <p className="muted">Đang tải danh sách hồ sơ PDI…</p> : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã Deal</th>
                <th>Khách hàng</th>
                <th>Mẫu xe / VIN</th>
                <th>Tiến độ PDI</th>
                <th>Điều kiện Giao xe</th>
                <th>Trạng thái</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {filtered.map(p => (
                <tr key={p.dealId} style={{ cursor: 'pointer' }} onClick={() => navigate(`/handover/${p.dealId}`)}>
                  <td>
                    <Link to={`/handover/${p.dealId}`} onClick={e => e.stopPropagation()}><strong>{p.dealCode}</strong></Link>
                  </td>
                  <td><strong>{p.customerName}</strong></td>
                  <td>
                    {p.modelName}
                    <div className="muted" style={{ fontSize: 11.5 }}>{p.vin || 'Chưa gán VIN'}</div>
                  </td>
                  <td>
                    <Badge text={`${p.pdiPassedCount}/${p.pdiTotalCount} hạng mục`} css={p.pdiPassedCount >= p.pdiTotalCount ? 'success' : 'warning'} />
                  </td>
                  <td>
                    <Badge text={p.isReady ? 'Sẵn sàng giao' : 'Còn điều kiện chờ'} css={p.isReady ? 'success' : 'warning'} />
                    {!p.isReady && p.blockingReasons?.length > 0 && (
                      <div className="muted" style={{ fontSize: 11 }}>{p.blockingReasons[0]}</div>
                    )}
                  </td>
                  <td><Badge text={p.statusText} css={p.statusCss || 'primary'} /></td>
                  <td className="right" onClick={e => e.stopPropagation()}>
                    <div className="actions">
                      <Link className="btn xs" to={`/handover/${p.dealId}`}>Mở PDI &amp; Bàn giao →</Link>
                      <Link className="btn ghost xs" to={`/deals/${p.dealId}`}>Hồ sơ Deal</Link>
                    </div>
                  </td>
                </tr>
              ))}
              {filtered.length === 0 && (
                <tr><td colSpan={7} className="muted" style={{ padding: 20 }}>Chưa có hồ sơ bàn giao nào.</td></tr>
              )}
            </tbody>
          </table>
        </div>
      )}
    </div>
  )
}
