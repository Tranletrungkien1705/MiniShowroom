import React, { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, fmtMoney } from '../api'
import { Badge, Flash } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const TABS = [
  { id: 'funnel', label: '1. Phễu 7 tầng' },
  { id: 'margin', label: '2. Biên lãi & CK' },
  { id: 'consultants', label: '3. TVBH Leaderboard' },
  { id: 'source-roi', label: '4. Nguồn Lead ROI' },
  { id: 'vin-aging', label: '5. Tuổi kho VIN' },
  { id: 'loans-ar', label: '6. Vay NH & Công nợ' },
  { id: 'test-drives', label: '7. Xe Lái thử & CSAT' },
  { id: 'pareto', label: '8. Pareto Mất/Hủy' },
  { id: 'tax-ledger', label: '9. Sổ Thuế LPTB & TT78' },
  { id: 'outbox', label: '10. Delivery & Fleet' }
]

export default function ReportsPage({ orgVersion, notify }) {
  const [bi, setBi] = useState(null)
  const [tab, setTab] = useState('funnel')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [salesPerson, setSalesPerson] = useState('')
  const [err, setErr] = useState('')

  const load = () => {
    setErr('')
    api.enterpriseBi({ from, to, salesPerson })
      .then(r => setBi(r.data))
      .catch(e => setErr(e.message))
  }

  useEffect(() => { load() }, [orgVersion])

  const exportParams = { from, to, salesPerson }

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (!bi) return { title: 'Báo cáo Enterprise BI', onExportExcel: null, onExportPdf: null }
    const funnel = bi.baseFunnel
    const tableByTab = {
      funnel: {
        title: 'BI 1. Phễu Chuyển đổi 7 Giai đoạn Showroom',
        subtitle: `Win Rate: ${funnel.winRatePct}% · Giao xe: ${funnel.deliveredCount}/${funnel.totalLeads} · Chu kỳ TB: ${funnel.avgCycleDays} ngày`,
        columns: ['Giai đoạn phễu', 'Hiện tại', 'Lũy kế đạt bước', 'CR bước trước (%)', 'CR từ đầu phễu (%)'],
        rows: (funnel.stages || []).map(s => [s.stageName, s.exactCount, s.reachedCount, `${s.conversionFromPrevPct}%`, `${s.conversionFromTopPct}%`])
      },
      margin: {
        title: 'BI 2. Doanh thu thuần, Rò rỉ Chiết khấu & Biên lãi theo Mẫu xe',
        subtitle: `Doanh thu: ${fmtMoney(funnel.totalGrossRevenue)} · Rò rỉ CK: ${funnel.discountLeakagePct}% · Lãi gộp: ${fmtMoney(funnel.estimatedGrossMargin)}`,
        columns: ['Mã xe', 'Mẫu xe', 'Báo giá', 'Đã cọc', 'Đã giao', 'Giá niêm yết', 'Chiết khấu', '% CK', 'Doanh thu thuần', 'Lãi gộp'],
        rows: (funnel.modelMetrics || []).map(m => [m.modelCode, m.modelName, m.unitsQuoted, m.unitsDeposited, m.unitsDelivered, m.listValue, m.totalDiscount, `${m.discountLeakagePct}%`, m.netRevenue, m.estimatedMargin])
      },
      consultants: {
        title: 'BI 3. Bảng xếp hạng Tư vấn Bán hàng (TVBH Leaderboard)',
        subtitle: `Hiệu suất bán hàng theo chi nhánh & chỉ tiêu tháng`,
        columns: ['Mã NV', 'Họ tên TVBH', 'Chi nhánh', 'Chỉ tiêu', 'Lead', 'Lái thử', 'Đã giao', '% Đạt KPI', '% CK TB', 'Doanh thu'],
        rows: (bi.consultantLeaderboard || []).map(c => [c.staffCode, c.fullName, c.branchCode, c.targetUnits, c.activeLeads, c.testDrivesDone, c.deliveredUnits, `${c.attainmentPct}%`, `${c.avgDiscountPct}%`, c.revenue])
      },
      'source-roi': {
        title: 'BI 4. Hiệu quả Nguồn Lead & ROI Kênh Marketing',
        subtitle: `Phân tích hiệu quả chuyển đổi từng kênh tiếp nhận khách hàng`,
        columns: ['Nguồn Lead', 'Số Lead', 'Lái thử', 'Thương vụ', 'Đã giao', 'Tỷ lệ chốt (%)', 'Doanh thu', 'Chiết khấu'],
        rows: (funnel.sourceRoi || []).map(s => [s.sourceName, s.leadsCount, s.testDrivesCount, s.dealsCount, s.deliveredCount, `${s.conversionRatePct}%`, s.totalRevenue, s.totalDiscount])
      },
      'vin-aging': {
        title: 'BI 5. Tuổi Tồn kho Xe thực tế theo Số VIN (Inventory Aging)',
        subtitle: `Tuổi kho bình quân: ${bi.avgInventoryDays} ngày · Giá trị tồn kho: ${fmtMoney(bi.totalInventoryValue)}`,
        columns: ['Số VIN', 'Mẫu xe', 'Chi nhánh', 'Màu sắc', 'Trạng thái', 'Tuổi kho (ngày)', 'Nhóm tuổi', 'Giá vốn'],
        rows: (bi.stockAgingRows || []).map(u => [u.vin, u.modelName, u.branchCode, u.exteriorColor, u.status, u.ageDays, u.bucket, u.costPrice])
      },
      'loans-ar': {
        title: 'BI 6. Công nợ Phải thu (AR) & Hồ sơ Tín dụng Ngân hàng',
        subtitle: `Đã giải ngân NH: ${fmtMoney(bi.totalDisbursedLoans)} · Công nợ AR: ${fmtMoney(bi.totalReceivable)}`,
        columns: ['Trạng thái Hồ sơ vay NH', 'Số hồ sơ', 'Tổng giá trị vay (VNĐ)'],
        rows: (bi.loanPipelineByStatus || []).map(l => [l.status, l.count, l.amount])
      },
      'test-drives': {
        title: 'BI 7. Hiệu suất Đội xe Lái thử (Demo Fleet & CSAT)',
        subtitle: `Tần suất vận hành đội xe lái thử & điểm hài lòng khách hàng`,
        columns: ['Mã xe Demo', 'Biển số', 'Mẫu xe', 'Chi nhánh', 'ODO (km)', 'Lượt đặt', 'Hoàn thành', 'CSAT TB'],
        rows: (bi.testDriveUtilization || []).map(d => [d.vehicleCode, d.plateNo, d.modelName, d.branchCode, d.currentOdo || 0, d.bookingsCount, d.doneCount, `${d.avgCsat}/5`])
      },
      pareto: {
        title: 'BI 8. Phân tích Pareto Nguyên nhân Mất khách & Hủy Hợp đồng',
        subtitle: `Thống kê lý do đóng hồ sơ để tối ưu tỷ lệ chốt Deal`,
        columns: ['Phân loại', 'Lý do chi tiết', 'Số vụ', 'Tỷ trọng (%)'],
        rows: (bi.lostAndCancelPareto || []).map(p => [p.category, p.reason, p.count, `${p.sharePct}%`])
      },
      'tax-ledger': {
        title: 'BI 9. Sổ cái Thuế GTGT, LPTB, Biển số & Hóa đơn ĐT TT78',
        subtitle: `Tổng thuế GTGT + LPTB: ${fmtMoney((bi.totalVatLedger || 0) + (bi.totalLptbLedger || 0))}`,
        columns: ['Mã Deal', 'Khách hàng', 'Mẫu xe', 'Tỉnh ĐK', 'Chưa VAT', 'VAT 10%', 'LPTB', 'Phí biển số', 'HĐĐT TT78'],
        rows: (bi.taxLedger || []).map(t => [t.dealCode, t.customerName, t.modelName, t.provinceCode, t.taxableBase, t.vatAmount, t.registrationFee, t.plateFee, t.einvoiceNo || 'Chưa xuất'])
      },
      outbox: {
        title: 'BI 10. Tiến độ Bàn giao PDI & Trạng thái Fleet Connectors',
        subtitle: `Outbox Sent: ${bi.outboxSentCount} · Failed: ${bi.outboxFailedCount}`,
        columns: ['Mã Deal', 'Khách hàng', 'Mẫu xe', 'VIN', 'Trạng thái', 'PDI', 'Sẵn sàng giao', 'Điều kiện còn thiếu'],
        rows: (funnel.deliveryPipeline || []).map(p => [p.dealCode, p.customerName, p.modelName, p.vin || '—', p.statusText, `${p.pdiPassedCount}/${p.pdiTotalCount}`, p.isReadyForHandover ? 'Đủ điều kiện' : 'Chưa đủ', (p.blockingReasons || []).join('; ')])
      }
    }
    const spec = tableByTab[tab] || tableByTab.funnel
    return {
      title: spec.title,
      onExportExcel: () => api.exportTableExcel({ ...spec, fileName: `MiniShowroom-BI-${tab}-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...spec, fileName: `MiniShowroom-BI-${tab}-${today}.pdf` })
    }
  }, [bi, tab, from, to, salesPerson])

  if (!bi) return err ? <Flash msg={{ ok: false, text: err }} /> : <p className="muted">Đang tổng hợp Báo cáo Enterprise BI (10 góc nhìn)…</p>

  const data = bi.baseFunnel
  const maxReached = Math.max(1, ...(data.stages || []).map(s => s.reachedCount))
  const maxSrcRev = Math.max(1, ...(data.sourceRoi || []).map(s => s.totalRevenue))

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Trung tâm Báo cáo Enterprise BI (10 Góc nhìn Quản trị)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>Phễu chuyển đổi, Lãi gộp, TVBH, Tuổi kho VIN, Tín dụng NH, Xe lái thử, Pareto, Thuế VN 2026 &amp; Fleet Outbox</div>
        </div>
        <div className="sp" />
        <input type="date" style={{ maxWidth: 145 }} value={from} onChange={e => setFrom(e.target.value)} title="Từ ngày" />
        <input type="date" style={{ maxWidth: 145 }} value={to} onChange={e => setTo(e.target.value)} title="Đến ngày" />
        <input style={{ maxWidth: 145 }} placeholder="Lọc NV Sale…" value={salesPerson} onChange={e => setSalesPerson(e.target.value)} />
        <button className="btn ghost sm" onClick={load}>Áp dụng</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi"><div className="v">{data.winRatePct}%</div><div className="l">Win Rate ({data.deliveredCount}/{data.totalLeads} KH)</div></div>
        <div className="kpi"><div className="v" style={{ fontSize: 18 }}>{fmtMoney(data.totalGrossRevenue)}</div><div className="l">Doanh thu hiệu lực · Lãi gộp {data.marginPct}%</div></div>
        <div className="kpi"><div className="v" style={{ color: 'var(--warning)' }}>{data.discountLeakagePct}%</div><div className="l">Rò rỉ Chiết khấu ({fmtMoney(data.totalDiscount)})</div></div>
        <div className="kpi"><div className="v" style={{ fontSize: 18 }}>{fmtMoney(bi.totalInventoryValue)}</div><div className="l">Giá trị Kho VIN (BQ {bi.avgInventoryDays} ngày)</div></div>
        <div className="kpi"><div className="v" style={{ color: 'var(--brand)', fontSize: 18 }}>{fmtMoney(bi.totalDisbursedLoans)}</div><div className="l">Đã giải ngân NH · AR {fmtMoney(bi.totalReceivable)}</div></div>
      </div>

      <div className="tab-strip">
        {TABS.map(t => (
          <button key={t.id} type="button" className={`tab-btn ${tab === t.id ? 'active' : ''}`} onClick={() => setTab(t.id)}>
            {t.label}
          </button>
        ))}
      </div>

      {tab === 'funnel' && (
        <div className="card">
          <h2>1. Biểu đồ Phễu Chuyển đổi 7 Giai đoạn &amp; Chu kỳ chốt TB ({data.avgCycleDays} ngày)</h2>
          <svg viewBox="0 0 600 285" style={{ width: '100%', maxWidth: 860, height: 'auto', display: 'block' }}>
            {(data.stages || []).map((s, idx) => {
              const y = 10 + idx * 38
              const barW = Math.max(24, Math.round((s.reachedCount / maxReached) * 320))
              return (
                <g key={s.stage}>
                  <text x="0" y={y + 20} fontSize="12" fontWeight="600" fill="#1e293b">{s.stageName}</text>
                  <rect x="175" y={y + 4} width="320" height="24" rx="5" fill="#f1f5f9" />
                  <rect x="175" y={y + 4} width={barW} height="24" rx="5" fill={idx === 6 ? '#16a34a' : '#0f766e'} />
                  <text x="183" y={y + 20} fontSize="11.5" fontWeight="700" fill={barW > 65 ? '#ffffff' : '#0f172a'}>
                    {s.reachedCount} KH ({s.conversionFromTopPct}%)
                  </text>
                  <text x="595" y={y + 20} textAnchor="end" fontSize="11.5" fontWeight="600" fill="#64748b">
                    Bước trước: {s.conversionFromPrevPct}%
                  </text>
                </g>
              )
            })}
          </svg>
        </div>
      )}

      {tab === 'margin' && (
        <div className="card">
          <h2>2. Doanh thu thuần, Rò rỉ Chiết khấu &amp; Biên lợi nhuận theo Mẫu xe</h2>
          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead>
                <tr>
                  <th>Mẫu xe</th><th className="right">BG / Cọc / Giao</th><th className="right">Giá niêm yết</th>
                  <th className="right">Chiết khấu</th><th className="right">% CK</th><th className="right">Doanh thu thuần</th><th className="right">Lãi gộp ước tính</th>
                </tr>
              </thead>
              <tbody>
                {(data.modelMetrics || []).map(m => (
                  <tr key={m.modelId}>
                    <td><strong>{m.modelName}</strong> <span className="pill">{m.modelCode}</span></td>
                    <td className="right">{m.unitsQuoted} / {m.unitsDeposited} / <strong>{m.unitsDelivered}</strong></td>
                    <td className="right">{fmtMoney(m.listValue)}</td>
                    <td className="right">{fmtMoney(m.totalDiscount)}</td>
                    <td className="right"><Badge text={`${m.discountLeakagePct}%`} css={m.discountLeakagePct > 5 ? 'warning' : 'info'} /></td>
                    <td className="right">{fmtMoney(m.netRevenue)}</td>
                    <td className="right" style={{ color: 'var(--success)', fontWeight: 700 }}>{fmtMoney(m.estimatedMargin)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'consultants' && (
        <div className="card">
          <h2>3. Bảng xếp hạng Tư vấn Bán hàng (Sales Consultant Leaderboard)</h2>
          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead>
                <tr>
                  <th>Mã NV</th><th>Tư vấn bán hàng</th><th>Chi nhánh</th><th className="right">Chỉ tiêu</th>
                  <th className="right">Lead</th><th className="right">Lái thử</th><th className="right">Đã giao</th>
                  <th className="right">% Đạt KPI</th><th className="right">% CK TB</th><th className="right">Doanh thu</th>
                </tr>
              </thead>
              <tbody>
                {(bi.consultantLeaderboard || []).map(c => (
                  <tr key={c.staffCode}>
                    <td><strong>{c.staffCode}</strong></td><td><strong>{c.fullName}</strong></td><td>{c.branchCode}</td>
                    <td className="right">{c.targetUnits}</td><td className="right">{c.activeLeads}</td>
                    <td className="right">{c.testDrivesDone}</td><td className="right"><strong>{c.deliveredUnits}</strong></td>
                    <td className="right"><Badge text={`${c.attainmentPct}%`} css={c.attainmentPct >= 50 ? 'success' : 'warning'} /></td>
                    <td className="right">{c.avgDiscountPct}%</td>
                    <td className="right"><strong>{fmtMoney(c.revenue)}</strong></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'source-roi' && (
        <div className="card">
          <h2>4. Hiệu quả Nguồn Lead &amp; ROI Kênh Marketing</h2>
          <svg viewBox="0 0 600 220" style={{ width: '100%', maxWidth: 820, height: 'auto', display: 'block', marginBottom: 14 }}>
            {(data.sourceRoi || []).map((s, idx) => {
              const y = 12 + idx * 39
              const barW = Math.max(12, Math.round((s.totalRevenue / maxSrcRev) * 290))
              return (
                <g key={s.source}>
                  <text x="0" y={y + 19} fontSize="12" fontWeight="600" fill="#1e293b">{s.sourceName}</text>
                  <rect x="120" y={y + 4} width="290" height="22" rx="5" fill="#eef2ff" />
                  <rect x="120" y={y + 4} width={barW} height="22" rx="5" fill="#0284c7" />
                  <text x="420" y={y + 19} fontSize="11.5" fontWeight="600" fill="#0f172a">
                    {s.leadsCount} Lead · {s.deliveredCount} Giao · {fmtMoney(s.totalRevenue)}
                  </text>
                </g>
              )
            })}
          </svg>
        </div>
      )}

      {tab === 'vin-aging' && (
        <div className="card">
          <h2>5. Tuổi Tồn kho Xe thực tế theo Số VIN (Inventory Aging &amp; DIO: {bi.avgInventoryDays} ngày)</h2>
          <div className="grid kpis" style={{ marginBottom: 14 }}>
            {(bi.agingBuckets || []).map(b => (
              <div className="kpi" key={b.bucket}>
                <div className="v">{b.unitsCount} xe <span className="muted" style={{ fontSize: 13 }}>({b.sharePct}%)</span></div>
                <div className="l">{b.bucket} · {fmtMoney(b.inventoryValue)}</div>
              </div>
            ))}
          </div>
          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead>
                <tr><th>Số VIN</th><th>Dòng xe</th><th>Chi nhánh</th><th>Màu sắc</th><th>Trạng thái</th><th className="right">Tuổi kho</th><th>Nhóm tuổi</th><th className="right">Giá vốn</th></tr>
              </thead>
              <tbody>
                {(bi.stockAgingRows || []).map(u => (
                  <tr key={u.vin}>
                    <td><strong>{u.vin}</strong></td><td>{u.modelName}</td><td>{u.branchCode}</td><td>{u.exteriorColor}</td>
                    <td><Badge text={u.status} css={u.status === 'InStock' ? 'success' : 'warning'} /></td>
                    <td className="right"><strong>{u.ageDays} ngày</strong></td>
                    <td><Badge text={u.bucket} css={u.ageDays > 60 ? 'danger' : u.ageDays > 30 ? 'warning' : 'success'} /></td>
                    <td className="right">{fmtMoney(u.costPrice)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'loans-ar' && (
        <div className="card">
          <h2>6. Công nợ Phải thu (AR) &amp; Hồ sơ Tín dụng Ngân hàng</h2>
          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead><tr><th>Trạng thái Hồ sơ vay NH</th><th className="right">Số hồ sơ</th><th className="right">Tổng giá trị vay</th></tr></thead>
              <tbody>
                {(bi.loanPipelineByStatus || []).map((l, idx) => (
                  <tr key={idx}>
                    <td><Badge text={l.status} css={l.status === 'Disbursed' ? 'success' : l.status === 'GuaranteeIssued' ? 'warning' : 'info'} /></td>
                    <td className="right">{l.count}</td>
                    <td className="right"><strong>{fmtMoney(l.amount)}</strong></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'test-drives' && (
        <div className="card">
          <h2>7. Hiệu suất Đội xe Lái thử (Demo Fleet Utilization &amp; CSAT)</h2>
          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead><tr><th>Mã xe</th><th>Biển số</th><th>Mẫu xe</th><th>Chi nhánh</th><th className="right">ODO</th><th className="right">Lượt đặt</th><th className="right">Hoàn thành</th><th className="right">CSAT TB</th></tr></thead>
              <tbody>
                {(bi.testDriveUtilization || []).map(d => (
                  <tr key={d.vehicleCode}>
                    <td><strong>{d.vehicleCode}</strong></td><td><span className="pill">{d.plateNo}</span></td><td>{d.modelName}</td><td>{d.branchCode}</td>
                    <td className="right">{(d.currentOdo || 0).toLocaleString('vi-VN')} km</td><td className="right">{d.bookingsCount}</td>
                    <td className="right">{d.doneCount}</td><td className="right"><Badge text={`${d.avgCsat}/5 ★`} css="success" /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'pareto' && (
        <div className="card">
          <h2>8. Phân tích Pareto Nguyên nhân Mất khách &amp; Hủy Hợp đồng</h2>
          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead><tr><th>Nhóm</th><th>Lý do thực tế</th><th className="right">Số vụ</th><th className="right">Tỷ trọng</th></tr></thead>
              <tbody>
                {(bi.lostAndCancelPareto || []).map((p, idx) => (
                  <tr key={idx}>
                    <td><Badge text={p.category} css={p.category === 'DealCancel' ? 'danger' : 'warning'} /></td>
                    <td>{p.reason}</td><td className="right"><strong>{p.count}</strong></td><td className="right">{p.sharePct}%</td>
                  </tr>
                ))}
                {(bi.lostAndCancelPareto || []).length === 0 && <tr><td colSpan={4} className="muted">Chưa ghi nhận vụ mất khách / hủy nào.</td></tr>}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'tax-ledger' && (
        <div className="card">
          <h2>9. Sổ Cái Thuế GTGT, LPTB, Biển số &amp; Hóa đơn Điện tử TT78</h2>
          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead><tr><th>Mã Deal</th><th>Khách hàng</th><th>Mẫu xe</th><th>Tỉnh ĐK</th><th className="right">Chưa VAT</th><th className="right">VAT 10%</th><th className="right">LPTB</th><th className="right">Biển số</th><th>HĐĐT TT78</th></tr></thead>
              <tbody>
                {(bi.taxLedger || []).map(t => (
                  <tr key={t.dealCode}>
                    <td><strong>{t.dealCode}</strong></td><td>{t.customerName}</td><td>{t.modelName}</td><td><span className="pill">{t.provinceCode}</span></td>
                    <td className="right">{fmtMoney(t.taxableBase)}</td><td className="right">{fmtMoney(t.vatAmount)}</td>
                    <td className="right">{fmtMoney(t.registrationFee)}</td><td className="right">{fmtMoney(t.plateFee)}</td>
                    <td>{t.einvoiceNo ? <Badge text={t.einvoiceNo} css="success" /> : <span className="muted">Chưa xuất</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'outbox' && (
        <div className="card">
          <h2>10. Tiến độ Bàn giao PDI &amp; Trạng thái Fleet Connectors ({bi.outboxSentCount} Sent · {bi.outboxFailedCount} Failed)</h2>
          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead><tr><th>Mã Deal</th><th>Khách hàng</th><th>Mẫu xe</th><th>VIN</th><th>Trạng thái</th><th>PDI</th><th>Điều kiện Giao xe</th><th className="right">Mở</th></tr></thead>
              <tbody>
                {(data.deliveryPipeline || []).map(p => (
                  <tr key={p.dealId}>
                    <td><strong>{p.dealCode}</strong></td><td>{p.customerName}</td><td>{p.modelName}</td><td>{p.vin || '—'}</td>
                    <td><Badge text={p.statusText} css={p.isReadyForHandover ? 'success' : 'warning'} /></td>
                    <td>{p.pdiPassedCount}/{p.pdiTotalCount}</td>
                    <td style={{ fontSize: 12 }}>
                      {p.isReadyForHandover ? <span style={{ color: 'var(--success)', fontWeight: 600 }}>Đủ điều kiện</span> : <span style={{ color: 'var(--danger)' }}>{p.blockingReasons.join(' · ')}</span>}
                    </td>
                    <td className="right"><Link className="btn ghost xs" to={`/handover?dealId=${p.dealId}`}>PDI →</Link></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </>
  )
}
