import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, fmtDateTime, fmtMoney } from '../api'
import { VinaScene } from '../scene/VinaScene.jsx'
import { VinaWorkflowMap } from '../vinacore-ui/index.js'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const loadScene = () => import('../scene/turntable.js')
const PAINTS = [['trắng', '#eceae4'], ['đen', '#17181c'], ['bạc', '#c3c8cd'], ['xám', '#747b84'], ['đỏ', '#a3182c'], ['xanh rừng', '#1f4a3c'], ['xanh', '#1d4c96'], ['vàng', '#c9a257'], ['nâu', '#5b3a29'], ['cam', '#c8571f']]
const paintOf = (name) => PAINTS.find(([k]) => (name || '').toLowerCase().includes(k))?.[1] || '#8d2438'
const bodyOf = (m) => { const s = `${m.segment || ''} ${m.name} ${m.variant || ''}`.toLowerCase(); return /bán tải|pickup|ranger|hilux/.test(s) ? 'pickup' : /sedan|accent|elantra|vios|city/.test(s) ? 'sedan' : /hatch|i10|morning/.test(s) ? 'hatch' : 'suv' }
const isToday = (v) => new Date(v).toDateString() === new Date().toDateString()
const daysIn = (v) => Math.max(0, Math.floor((Date.now() - new Date(v)) / 864e5))

/** Một mảng số liệu tự tải: hỏng mảng nào báo ở mảng đó. */
function useFeed(call) {
  const [feed, setFeed] = useState({ data: null, error: '' })
  const reload = useCallback(() => {
    setFeed(f => ({ ...f, error: '' }))
    call().then(r => setFeed({ data: r.data?.items || r.data, error: '' })).catch(e => setFeed(f => ({ ...f, error: e.message })))
  }, [call])
  useEffect(() => { reload() }, [reload])
  return { ...feed, reload }
}
const getLeads = () => api.leads('', '', 1, 100)
const getModels = () => api.models(true)
const getUnits = () => api.mastersList('vehicles', { page: 1, pageSize: 100 })
const getDrives = () => api.testDrives({ status: 0 })

const Retry = ({ feed }) => feed.error ? <p className="nt-err" role="alert">Chưa tải được: {feed.error} <button type="button" onClick={feed.reload}>Thử lại</button></p> : null
const Num = ({ v }) => v == null ? <i className="nt-wait" aria-label="Đang tải" /> : v

export default function DashboardPage({ orgVersion }) {
  return <Floor key={orgVersion} />
}

function Floor() {
  const navigate = useNavigate()
  const stats = useFeed(api.dashboard)
  const counts = useFeed(api.workflowCounts)
  const leads = useFeed(getLeads)
  const models = useFeed(getModels)
  const units = useFeed(getUnits)
  const drives = useFeed(getDrives)
  const d = stats.data
  const wf = counts.data

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const funnelRows = ((d?.enterpriseFunnel?.length ? d.enterpriseFunnel : d?.funnel) || []).map((f, idx) => [
      idx + 1,
      f.stageText,
      f.count,
      `${d?.leads ? Math.round((f.count / Math.max(1, d.leads)) * 100) : 0}%`
    ])
    const payload = {
      title: 'Tổng quan Deal Desk Showroom 3S (7 Bước)',
      subtitle: d ? `Tổng Lead: ${d.leads} · Đang theo đuổi: ${d.active} · Lái thử 7 ngày: ${d.testDrivesWeek} · Doanh thu tháng: ${fmtMoney(d.revenueMonth)}` : 'Đang tải...',
      columns: ['STT', 'Giai đoạn Phễu Showroom', 'Số khách hàng', 'Tỷ trọng / Tổng Lead'],
      rows: funnelRows
    }
    return {
      title: payload.title,
      onExportExcel: d ? () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-TongQuan-DealDesk-${today}.xlsx` }) : null,
      onExportPdf: d ? () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-TongQuan-DealDesk-${today}.pdf` }) : null
    }
  }, [d])

  const stock = useMemo(() => (units.data || []).filter(u => u.status !== 'Delivered'), [units.data])
  const shown = useMemo(() => (models.data || []).map(m => ({ ...m, stock: stock.filter(u => u.modelId === m.id).length })).sort((a, b) => b.stock - a.stock).slice(0, 6), [models.data, stock])
  const scene = useMemo(() => ({ cars: shown.map(m => ({ type: bodyOf(m), color: paintOf(m.color), stock: m.stock })) }), [shown])
  const items = shown.map(m => ({ label: m.name, note: units.data ? `${m.stock} xe trong kho, giá ${fmtMoney(m.listPrice)}` : fmtMoney(m.listPrice) }))
  const today = leads.data?.filter(l => isToday(l.createdAt))
  const next = (drives.data || []).filter(t => new Date(t.scheduledAt) >= new Date()).sort((a, b) => new Date(a.scheduledAt) - new Date(b.scheduledAt)).slice(0, 6)
  const old = stock.filter(u => u.arrivalDate && u.status !== 'InTransit').sort((a, b) => new Date(a.arrivalDate) - new Date(b.arrivalDate)).slice(0, 6)
  const funnel = (d?.enterpriseFunnel?.length ? d.enterpriseFunnel : d?.funnel) || []
  const maxF = Math.max(1, ...funnel.map(f => f.count))
  const todo = wf ? [
    [wf.b3Pending, 'báo giá chờ duyệt giảm giá', '/vin-hold-approvals'],
    [wf.b4PaymentsPending, 'phiếu thu chờ đối soát', '/payments'],
    [wf.b5PendingPdi, 'xe chưa kiểm tra xong trước khi giao', '/handover'],
    [wf.b6PendingPlate, 'thương vụ chờ biển số hoặc còn thiếu tiền', '/plate-registration'],
  ].filter(([n]) => n > 0) : []

  const b3Total = (wf?.b3Pending || 0) + (wf?.b3Reserved || 0)
  const workflowSteps = [
    {
      id: 'B1',
      stepNo: 1,
      phase: 'input',
      title: 'Tiếp khách Showroom & Lái thử',
      subtitle: 'Ghi nhận Walk-in/Hotline, điều xe Demo & lưu GPLX/CSAT lái thử',
      role: 'TVBH',
      count: wf?.b1Count ?? (d ? d.active + d.testDrivesWeek : 0),
      countLabel: 'khách/lịch',
      status: 'ok',
      route: '/leads'
    },
    {
      id: 'B2',
      stepNo: 2,
      phase: 'input',
      title: 'Báo giá & So sánh Trả góp',
      subtitle: 'Tính giá lăn bánh LPTB VN 2026 & mô phỏng lịch trả góp ngân hàng',
      role: 'TVBH',
      count: wf?.b2Count ?? d?.leads ?? 0,
      countLabel: 'báo giá',
      status: 'ok',
      route: '/quotations',
      passLabel: 'Giữ VIN 48h',
      passRoute: '/vin-hold-approvals',
      failLabel: 'Tính lại Lăn bánh',
      failRoute: '/calculator'
    },
    {
      id: 'B3',
      stepNo: 3,
      phase: 'approve',
      title: 'Giữ chỗ VIN 48h & Duyệt Giảm giá',
      subtitle: 'Giữ khung VIN 48h cho khách & phê duyệt chiết khấu vượt ngưỡng',
      role: 'Giám đốc SR',
      pendingCount: b3Total,
      countLabel: 'giữ/duyệt',
      status: (wf?.b3Pending || 0) > 0 ? 'warn' : 'ok',
      route: '/vin-hold-approvals',
      passLabel: 'Chốt HĐ & Thu cọc',
      passRoute: '/payments',
      failLabel: 'Điều chỉnh Báo giá',
      failRoute: '/quotations'
    },
    {
      id: 'B4',
      stepNo: 4,
      phase: 'process',
      title: 'Hợp đồng & Thu cọc VietQR',
      subtitle: 'Chốt HĐMB, sinh mã VietQR thu cọc & đối soát tiền về thực tế',
      role: 'Thu ngân',
      count: wf?.b4Count ?? d?.dealsOpen ?? 0,
      pendingCount: wf?.b4PaymentsPending || 0,
      countLabel: 'hồ sơ',
      status: (wf?.b4PaymentsPending || 0) > 0 ? 'warn' : 'ok',
      route: '/payments',
      passLabel: 'Kiểm đếm & PDI',
      passRoute: '/handover',
      failLabel: 'Hồ sơ Vay NH',
      failRoute: '/loans'
    },
    {
      id: 'B5',
      stepNo: 5,
      phase: 'process',
      title: 'Đổi VIN / Lắp Phụ kiện & PDI',
      subtitle: 'Đổi VIN linh hoạt, kiểm đếm gói phụ kiện 3S & 12 hạng mục PDI',
      role: 'Kỹ thuật',
      pendingCount: wf?.b5PendingPdi ?? d?.dealsOpen ?? 0,
      countLabel: 'chờ PDI',
      status: (wf?.b5PendingPdi || 0) > 0 ? 'warn' : 'ok',
      route: '/handover',
      passLabel: 'Thanh toán & Bấm biển',
      passRoute: '/plate-registration',
      failLabel: 'Đổi VIN từ Kho xe',
      failRoute: '/masters/vehicles'
    },
    {
      id: 'B6',
      stepNo: 6,
      phase: 'finance',
      title: 'Thanh toán Đủ & Đăng ký Biển số',
      subtitle: 'Thu đủ đối ứng, giải ngân NH, xuất HĐĐT TT78 & bấm biển TT79',
      role: 'Kế toán',
      pendingCount: wf?.b6PendingPlate ?? 0,
      countLabel: 'chờ biển',
      status: (wf?.b6PendingPlate || 0) > 0 ? 'warn' : 'ok',
      route: '/plate-registration',
      passLabel: 'Lễ Giao xe & Tuổi kho',
      passRoute: '/reports',
      failLabel: 'Đối soát P&L / Escrow',
      failRoute: '/vin-pnl'
    },
    {
      id: 'B7',
      stepNo: 7,
      phase: 'done',
      title: 'Lễ Giao xe & Báo cáo Tuổi kho VIN',
      subtitle: 'Hoàn tất lễ bàn giao xe, đồng bộ Fleet & giám sát tuổi kho >60d',
      role: 'Quản lý',
      count: wf?.b7Delivered ?? 0,
      countLabel: 'xe giao',
      status: (wf?.b7AgingOver60 || 0) > 0 ? 'danger' : 'ok',
      route: '/reports'
    }
  ]

  return (
    <div className="nt" data-dash="tran-man">
      <section className="nt-top" aria-label="Sàn trưng bày">
        <VinaScene load={loadScene} data={scene} items={items} onPick={() => navigate('/models')} label="Xe trong kho theo mẫu" />
        <div className="nt-hero">
          <h1>Khách ghé hôm nay</h1>
          <strong className="nt-big"><Num v={today?.length} /></strong>
          <Retry feed={leads} />
          <div className="nt-act">
            <button type="button" className="nt-cta" onClick={() => navigate('/leads')}>Tiếp khách mới</button>
            <button type="button" className="nt-link" onClick={() => navigate('/calculator')}>Tính giá lăn bánh</button>
          </div>
        </div>
        <dl className="nt-strip">
          <div><dt>Đang theo đuổi</dt><dd><Num v={d?.active} /></dd></div>
          <div><dt>Lái thử 7 ngày</dt><dd><Num v={d?.testDrivesWeek} /></dd></div>
          <div><dt>Thương vụ đang mở</dt><dd><Num v={d?.dealsOpen} /></dd></div>
          <div><dt>Giao xe tháng này</dt><dd><Num v={d && fmtMoney(d.revenueMonth)} /></dd></div>
        </dl>
      </section>
      <Retry feed={stats} />

      <div className="nt-two">
        <section aria-label="Lịch lái thử">
          <h2>Lái thử sắp tới</h2>
          <Retry feed={drives} />
          {drives.data && !next.length && <p className="nt-none">Chưa có lịch nào. <button type="button" className="nt-link" onClick={() => navigate('/test-drives')}>Đặt lịch lái thử</button></p>}
          <ol className="nt-drive">
            {next.map(t => <li key={t.id}><button type="button" onClick={() => navigate(`/leads/${t.leadId}`)}><time dateTime={t.scheduledAt}>{fmtDateTime(t.scheduledAt)}</time><strong>{t.leadName}</strong><span>{t.modelName}</span></button></li>)}
          </ol>
        </section>
        <section aria-label="Việc cần xử lý">
          <h2>Cần xử lý</h2>
          <Retry feed={counts} />
          {wf && !todo.length && <p className="nt-none">Không còn việc tồn.</p>}
          <ul className="nt-todo">{todo.map(([n, text, to]) => <li key={to}><button type="button" onClick={() => navigate(to)}><b>{n}</b><span>{text}</span></button></li>)}</ul>
        </section>
      </div>

      <section aria-label="Phễu khách hàng">
        <h2>Từ ghé xem đến nhận xe</h2>
        <ol className="nt-funnel">
          {funnel.map(f => <li key={f.stage} className={f.count ? '' : 'is-none'} style={{ '--w': `${Math.max(6, (f.count / maxF) * 100)}%` }}><b>{f.count}</b><i /><span>{f.stageText}</span></li>)}
        </ol>
      </section>

      <section aria-label="Xe nằm kho lâu nhất">
        <header><h2>Xe nằm kho lâu nhất</h2><button type="button" className="nt-link" onClick={() => navigate('/masters/vehicles')}>Mở kho xe</button></header>
        <Retry feed={units} />
        {units.data && !old.length && <p className="nt-none">Kho đang trống.</p>}
        <ul className="nt-old">
          {old.map(u => { const n = daysIn(u.arrivalDate); return <li key={u.id} className={n > 60 ? 'is-late' : ''}><b>{n}<small> ngày</small></b><strong>{u.modelName}</strong><span>{u.exteriorColor}</span><code>{u.vin}</code></li> })}
        </ul>
      </section>

      <div className="nt-flow">
        <VinaWorkflowMap
          title="Quy trình bán xe, 7 bước"
          subtitle="Từ tiếp khách đến giao xe."
          steps={workflowSteps}
          activeStepId="B1"
          onSelectStep={(step) => step?.route && navigate(step.route)}
        />
      </div>
    </div>
  )
}
