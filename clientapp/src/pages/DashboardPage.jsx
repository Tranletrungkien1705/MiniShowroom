import React, { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, fmtMoney } from '../api'
import { VinaWorkflowMap } from '../vinacore-ui/index.js'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function DashboardPage({ orgVersion, notify }) {
  const navigate = useNavigate()
  const [d, setD] = useState(null)
  const [wf, setWf] = useState(null)
  const [cache, setCache] = useState('')

  useEffect(() => {
    Promise.all([
      api.dashboard(),
      api.workflowCounts().catch(() => ({ data: null }))
    ]).then(([dashRes, wfRes]) => {
      setD(dashRes.data)
      setCache(dashRes.cache || '')
      setWf(wfRes?.data || null)
    })
  }, [orgVersion])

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

  if (!d) return <p className="muted">Đang tải tổng quan showroom…</p>
  const funnelList = d.enterpriseFunnel?.length ? d.enterpriseFunnel : d.funnel
  const maxF = Math.max(1, ...funnelList.map(f => f.count))

  const b3Total = (wf?.b3Pending || 0) + (wf?.b3Reserved || 0)
  const workflowSteps = [
    {
      id: 'B1',
      stepNo: 1,
      phase: 'input',
      title: 'Tiếp khách Showroom & Lái thử',
      subtitle: 'Ghi nhận Walk-in/Hotline, điều xe Demo & lưu GPLX/CSAT lái thử',
      role: 'TVBH',
      count: wf?.b1Count ?? (d.active + d.testDrivesWeek),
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
      count: wf?.b2Count ?? d.leads,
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
      count: wf?.b4Count ?? d.dealsOpen,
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
      pendingCount: wf?.b5PendingPdi ?? d.dealsOpen,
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
    <>
      <VinaWorkflowMap
        title="Luồng Deal Desk Showroom 3S (7 Bước Đầu – Cuối)"
        subtitle="Theo dõi số liệu sống từ lúc tiếp khách đến lễ giao xe & tuổi kho VIN · Bấm từng bước để xử lý trực tiếp."
        steps={workflowSteps}
        activeStepId="B1"
        onSelectStep={(step) => step?.route && navigate(step.route)}
      />

      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Tổng quan bán hàng Showroom {cache && <span className="pill">cache: {cache}</span>}</h1>
        <div className="sp" />
        <Link className="btn ghost sm" to="/calculator">Tính lăn bánh &amp; Trả góp</Link>
        <Link className="btn ghost sm" to="/handover">Checklist Giao xe &amp; PDI</Link>
        <Link className="btn sm" to="/reports">Báo cáo BI (10 góc nhìn)</Link>
      </div>

      <div className="grid kpis" style={{ marginBottom: 16 }}>
        <div className="kpi"><div className="v">{d.leads}</div><div className="l">Tổng khách hàng (Lead)</div></div>
        <div className="kpi"><div className="v">{d.active}</div><div className="l">Khách đang theo đuổi</div></div>
        <div className="kpi"><div className="v">{d.testDrivesWeek}</div><div className="l">Lịch lái thử (7 ngày)</div></div>
        <div className="kpi"><div className="v">{d.dealsOpen}</div><div className="l">Thương vụ đang mở</div></div>
        <div className="kpi">
          <div className="v" style={{ color: 'var(--success)', fontSize: 20 }}>{fmtMoney(d.revenueMonth)}</div>
          <div className="l">Doanh thu giao xe tháng</div>
        </div>
      </div>

      <div className="grid-2">
        <div className="card funnel">
          <h2>Phễu chuyển đổi 7 giai đoạn Enterprise</h2>
          {funnelList.map(f => (
            <div className="bar" key={f.stage}>
              <div className="lbl">{f.stageText}</div>
              <div className="track">
                <div className="fill" style={{ width: `${(f.count / maxF) * 100}%` }} />
              </div>
              <div className="n">{f.count} KH</div>
            </div>
          ))}
        </div>

        <div className="card">
          <h2>Truy cập nhanh quy trình Deal Desk</h2>
          <div className="grid" style={{ gap: 10 }}>
            <Link to="/vin-hold-approvals" className="check-item" style={{ textDecoration: 'none', color: 'inherit' }}>
              <div style={{ flex: 1 }}>
                <strong>B3 · Giữ chỗ VIN 48h &amp; Duyệt Giảm giá</strong>
                <div className="muted" style={{ fontSize: 12.5 }}>Giữ số VIN 48h cho khách &amp; duyệt báo giá vượt ngưỡng TVBH.</div>
              </div>
              <span className="pill">Mở →</span>
            </Link>
            <Link to="/payments" className="check-item" style={{ textDecoration: 'none', color: 'inherit' }}>
              <div style={{ flex: 1 }}>
                <strong>B4 · Thu cọc VietQR &amp; Đối soát Ngân hàng</strong>
                <div className="muted" style={{ fontSize: 12.5 }}>Sinh mã VietQR thu cọc &amp; mở khóa DepositCleared trên PDI.</div>
              </div>
              <span className="pill">Mở →</span>
            </Link>
            <Link to="/handover" className="check-item" style={{ textDecoration: 'none', color: 'inherit' }}>
              <div style={{ flex: 1 }}>
                <strong>B5 · Đổi VIN, Lắp Phụ kiện &amp; PDI 12 hạng mục</strong>
                <div className="muted" style={{ fontSize: 12.5 }}>Đổi VIN nhanh, chọn gói phụ kiện 3S &amp; kiểm tra PDI trước giao.</div>
              </div>
              <span className="pill">Mở →</span>
            </Link>
            <Link to="/plate-registration" className="check-item" style={{ textDecoration: 'none', color: 'inherit' }}>
              <div style={{ flex: 1 }}>
                <strong>B6 · Thanh toán Đủ &amp; Đăng ký Biển số TT79</strong>
                <div className="muted" style={{ fontSize: 12.5 }}>Tất toán công nợ, kiểm tra LPTB, HĐĐT TT78 &amp; cập nhật biển số.</div>
              </div>
              <span className="pill">Mở →</span>
            </Link>
          </div>
        </div>
      </div>
    </>
  )
}
