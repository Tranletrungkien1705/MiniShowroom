import React, { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, fmtMoney } from '../api'

export default function DashboardPage({ orgVersion, notify }) {
  const [d, setD] = useState(null)
  const [cache, setCache] = useState('')
  useEffect(() => {
    api.dashboard().then(r => { setD(r.data); setCache(r.cache || '') })
  }, [orgVersion])

  if (!d) return <p className="muted">Đang tải tổng quan showroom…</p>
  const funnelList = d.enterpriseFunnel?.length ? d.enterpriseFunnel : d.funnel
  const maxF = Math.max(1, ...funnelList.map(f => f.count))

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Tổng quan bán hàng Showroom {cache && <span className="pill">cache: {cache}</span>}</h1>
        <div className="sp" />
        <button className="btn teal sm" onClick={() => api.exportExcel().catch(e => notify?.(false, e.message))}>Xuất Excel (.xlsx)</button>
        <button className="btn blue sm" onClick={() => api.exportPdf().catch(e => notify?.(false, e.message))}>In / Tải PDF</button>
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
          <h2>Truy cập nhanh quy trình Pro Tier</h2>
          <div className="grid" style={{ gap: 10 }}>
            <Link to="/leads" className="check-item" style={{ textDecoration: 'none', color: 'inherit' }}>
              <div style={{ flex: 1 }}>
                <strong>1. Phễu Khách hàng &amp; Chuyển giai đoạn</strong>
                <div className="muted" style={{ fontSize: 12.5 }}>Quản lý 7 bước bán xe chuẩn, bắt buộc lý do khi mất khách/hủy, phân trang 15/25/50.</div>
              </div>
              <span className="pill">Mở →</span>
            </Link>
            <Link to="/test-drives" className="check-item" style={{ textDecoration: 'none', color: 'inherit' }}>
              <div style={{ flex: 1 }}>
                <strong>2. Điều phối Lịch Lái thử Toàn Showroom</strong>
                <div className="muted" style={{ fontSize: 12.5 }}>Ghi nhận GPLX, ODO, CSAT, cập nhật Hoàn thành / Không đến / Hủy.</div>
              </div>
              <span className="pill">Mở →</span>
            </Link>
            <Link to="/calculator" className="check-item" style={{ textDecoration: 'none', color: 'inherit' }}>
              <div style={{ flex: 1 }}>
                <strong>3. Công cụ Tính Lăn bánh VN 2026 &amp; Trả góp</strong>
                <div className="muted" style={{ fontSize: 12.5 }}>LPTB 12%/10%/0% xe điện BEV, biển số 20tr/1tr/200k, bảng trả nợ &amp; xuất PDF/Excel.</div>
              </div>
              <span className="pill">Mở →</span>
            </Link>
            <Link to="/handover" className="check-item" style={{ textDecoration: 'none', color: 'inherit' }}>
              <div style={{ flex: 1 }}>
                <strong>4. Biên bản PDI 12 hạng mục &amp; Bàn giao xe</strong>
                <div className="muted" style={{ fontSize: 12.5 }}>Chặn giao xe khi thiếu VIN/PDI/Cọc/HĐĐT TT78 + sơ đồ tích hợp 5 app.</div>
              </div>
              <span className="pill">Mở →</span>
            </Link>
          </div>
        </div>
      </div>
    </>
  )
}
