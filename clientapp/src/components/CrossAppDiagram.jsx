import React, { useState } from 'react'

const NODES = [
  {
    key: 'QinvoiceLite',
    x: 30, y: 230, w: 175, h: 86,
    title: 'QinvoiceLite',
    sub: 'XML TT78 2.1.0 + XAdES',
    endpoint: 'POST /api/v1/invoices/xml-tt78',
    writeBack: 'EinvoiceNo',
    desc: 'Phát hành Hóa đơn GTGT bán xe kèm Số khung, Số máy, VIN và thẻ <TgTTTBChu> đọc số thành chữ tiếng Việt.'
  },
  {
    key: 'MiniInsurance',
    x: 225, y: 230, w: 175, h: 86,
    title: 'MiniInsurance',
    sub: 'Cấp BH TNDS + Vật chất',
    endpoint: 'POST /api/ext/auto-policy',
    writeBack: 'InsurancePolicyCode',
    desc: 'Tự động lập đơn bảo hiểm TNDS bắt buộc ngay khi bàn giao xe và ghi ngược mã HDBH về hợp đồng.'
  },
  {
    key: 'MiniStamp',
    x: 420, y: 230, w: 175, h: 86,
    title: 'MiniStamp',
    sub: 'Tem QR + Kích hoạt BH',
    endpoint: 'POST /api/ext/vehicle-stamp',
    writeBack: 'WarrantyStampCode',
    desc: 'Sinh mã tem QR chống giả & kích hoạt bảo hành 36–84 tháng gắn với số VIN.'
  },
  {
    key: 'MiniLoyalty',
    x: 615, y: 230, w: 175, h: 86,
    title: 'MiniLoyalty',
    sub: 'Tích điểm & Hạng TV',
    endpoint: 'POST /api/ext/auto-earn',
    writeBack: 'LoyaltyInfo',
    desc: 'Tự động ghi danh hội viên & cộng điểm thưởng theo giá trị xe bàn giao.'
  },
  {
    key: 'MiniNotify',
    x: 810, y: 230, w: 160, h: 86,
    title: 'MiniNotify',
    sub: 'SMS / Zalo chúc mừng',
    endpoint: 'POST /api/send',
    writeBack: 'SmsDelivered',
    desc: 'Gửi tin nhắn chúc mừng nhận xe kèm số hợp đồng và mã bảo hiểm (fire-and-forget + ILogger warning).'
  }
]

export default function CrossAppDiagram({ integrations = [], deal }) {
  const [selected, setSelected] = useState(NODES[0].key)
  const map = Object.fromEntries((integrations || []).map(i => [i.service, i]))
  const activeNode = NODES.find(n => n.key === selected) || NODES[0]
  const activeState = map[activeNode.key]

  return (
    <div className="card" style={{ marginTop: 14 }}>
      <div className="row" style={{ marginBottom: 8 }}>
        <div style={{ flex: 1 }}>
          <h2 style={{ margin: 0 }}>Sơ đồ Tích hợp Hệ sinh thái khi Giao xe (Pure React SVG)</h2>
          <div className="muted" style={{ fontSize: 12.5 }}>
            Nhấp vào từng hệ thống vệ tinh để xem endpoint, trường ghi ngược và trạng thái đồng bộ thực tế của Deal {deal?.code || ''}.
          </div>
        </div>
        <span className="pill">5 kết nối liên ứng dụng</span>
      </div>

      <div style={{ overflowX: 'auto' }}>
        <svg viewBox="0 0 1000 345" style={{ width: '100%', minWidth: 720, height: 'auto', display: 'block' }} role="img" aria-label="Sơ đồ tích hợp giao xe MiniShowroom">
          <defs>
            <marker id="sr-arw" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="6" markerHeight="6" orient="auto-start-reverse">
              <path d="M0,0 L10,5 L0,10 z" fill="#64748b" />
            </marker>
            <marker id="sr-arw-ok" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="6" markerHeight="6" orient="auto-start-reverse">
              <path d="M0,0 L10,5 L0,10 z" fill="#0f766e" />
            </marker>
          </defs>

          {/* Top Deal State Machine Rail */}
          <rect x="40" y="20" width="170" height="52" rx="10" fill="#f8fafc" stroke="#cbd5e1" />
          <text x="125" y="43" textAnchor="middle" fontSize="13.5" fontWeight="700" fill="#0f172a">Báo giá (Quoted)</text>
          <text x="125" y="60" textAnchor="middle" fontSize="11" fill="#64748b">VN 2026 Tax/LPTB</text>

          <line x1="212" y1="46" x2="266" y2="46" stroke="#64748b" strokeWidth="1.6" markerEnd="url(#sr-arw)" />

          <rect x="270" y="20" width="180" height="52" rx="10" fill="#fffbeb" stroke="#f59e0b" />
          <text x="360" y="43" textAnchor="middle" fontSize="13.5" fontWeight="700" fill="#92400e">Đã cọc + VIN</text>
          <text x="360" y="60" textAnchor="middle" fontSize="11" fill="#b45309">Deposited + Bank</text>

          <line x1="452" y1="46" x2="506" y2="46" stroke="#0f766e" strokeWidth="1.8" markerEnd="url(#sr-arw-ok)" />

          <rect x="510" y="20" width="200" height="52" rx="10" fill="#f0fdfa" stroke="#0f766e" strokeWidth="2" />
          <text x="610" y="43" textAnchor="middle" fontSize="13.5" fontWeight="700" fill="#0f766e">12 PDI + Checklist</text>
          <text x="610" y="60" textAnchor="middle" fontSize="11" fill="#115e59">Guard bắt buộc trước giao</text>

          <line x1="712" y1="46" x2="766" y2="46" stroke="#0f766e" strokeWidth="1.8" markerEnd="url(#sr-arw-ok)" />

          <rect x="770" y="16" width="190" height="60" rx="10" fill="#0f766e" stroke="#115e59" strokeWidth="2" />
          <text x="865" y="42" textAnchor="middle" fontSize="14" fontWeight="700" fill="#ffffff">HandoverCompleted</text>
          <text x="865" y="61" textAnchor="middle" fontSize="11" fill="#ccfbf1">Kích hoạt 5 dịch vụ Fleet</text>

          {/* Distribution bus */}
          <path d="M865,76 L865,130 L118,130" fill="none" stroke="#0f766e" strokeWidth="1.6" strokeDasharray="5 4" />
          <text x="40" y="122" fontSize="11" fontWeight="600" fill="#0f766e">ON HandoverCompleted — try/catch độc lập + ILogger warning (không chặn giao xe)</text>

          {NODES.map(n => {
            const st = map[n.key]
            const synced = Boolean(st?.synced)
            const isSel = selected === n.key
            const cx = n.x + n.w / 2
            return (
              <g key={n.key} style={{ cursor: 'pointer' }} onClick={() => setSelected(n.key)}>
                <line x1={cx} y1="130" x2={cx} y2={n.y - 4}
                  stroke={synced ? '#0f766e' : '#94a3b8'}
                  strokeWidth={isSel ? '2.4' : '1.6'}
                  strokeDasharray="4 3"
                  markerEnd={synced ? 'url(#sr-arw-ok)' : 'url(#sr-arw)'} />
                <rect x={n.x} y={n.y} width={n.w} height={n.h} rx="10"
                  fill={isSel ? '#f0fdfa' : '#ffffff'}
                  stroke={isSel ? '#0f766e' : (synced ? '#14b8a6' : '#cbd5e1')}
                  strokeWidth={isSel ? '2.2' : '1.2'} />
                <text x={n.x + 12} y={n.y + 24} fontSize="13.5" fontWeight="700" fill="#0f172a">{n.title}</text>
                <text x={n.x + 12} y={n.y + 42} fontSize="11.5" fill="#475569">{n.sub}</text>
                <text x={n.x + 12} y={n.y + 62} fontSize="11" fontWeight="600" fill={synced ? '#16a34a' : '#d97706'}>
                  {synced ? '● Đã đồng bộ' : '○ Chờ giao xe'}
                </text>
                <text x={n.x + 12} y={n.y + 77} fontSize="10.5" fill="#64748b">{st?.value ? String(st.value).slice(0, 24) : n.writeBack}</text>
              </g>
            )
          })}
        </svg>
      </div>

      <div style={{ marginTop: 10, padding: '10px 14px', borderRadius: 10, background: '#f8fafc', border: '1px solid var(--line)' }}>
        <div className="row" style={{ marginBottom: 4 }}>
          <strong>{activeNode.title}</strong>
          <span className="pill">{activeNode.endpoint}</span>
          <span className="pill">Ghi ngược: {activeNode.writeBack}</span>
          <span className={`badge ${activeState?.synced ? 'success' : 'warning'}`} style={{ flex: 'none' }}>
            {activeState?.synced ? 'Đã ghi nhận' : 'Chưa kích hoạt'}
          </span>
        </div>
        <div style={{ fontSize: 13 }}>{activeNode.desc}</div>
        {activeState?.value && (
          <div style={{ marginTop: 4, fontSize: 12.5, color: 'var(--brand)', fontWeight: 600 }}>
            Giá trị hiện tại: {activeState.value}
          </div>
        )}
      </div>
    </div>
  )
}
