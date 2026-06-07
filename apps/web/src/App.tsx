import {
  useEffect,
  useRef,
  useState,
  type CSSProperties,
  type ReactNode,
} from 'react'
import './App.css'

type PlannedFeature = {
  code: string
  title: string
  description: string
  module: string
}

type ProjectStatus = {
  label: string
  detail: string
  value: string
  tone: 'active' | 'pending' | 'planned'
}

type SupportIssue = {
  title: string
  detail: string
}

const plannedFeatures: PlannedFeature[] = [
  {
    code: 'DL',
    title: 'Tải đúng bộ cài cần thiết',
    description:
      'Tập trung các bộ cài đã được xác nhận để học viên không phải tự tìm file từ nguồn không rõ.',
    module: 'Nguồn tải chính thức',
  },
  {
    code: 'GUIDE',
    title: 'Hướng dẫn cài đặt từng bước',
    description:
      'Giải thích ngắn gọn bằng tiếng Việt, phù hợp cả với người không quen thao tác trên máy tính.',
    module: 'Hướng dẫn cài đặt',
  },
  {
    code: 'VER',
    title: 'Kiểm tra phiên bản trước khi cài',
    description:
      'Đối chiếu phiên bản hiện có và phiên bản cần dùng trước khi bắt đầu quá trình cài đặt.',
    module: 'Kiểm tra phiên bản',
  },
  {
    code: 'HELP',
    title: 'Hỗ trợ xử lý lỗi thường gặp',
    description:
      'Cung cấp hướng dẫn ban đầu khi Windows cảnh báo, file không tải được hoặc ứng dụng học gặp lỗi.',
    module: 'Xử lý lỗi thường gặp',
  },
]

const projectStatuses: ProjectStatus[] = [
  {
    label: 'Website giới thiệu',
    detail: 'Trang thông tin và trạng thái dự án',
    value: 'Đang thực hiện',
    tone: 'active',
  },
  {
    label: 'WinUI 3 Installer',
    detail: 'Ứng dụng cài đặt dành cho Windows',
    value: 'Chưa phát triển',
    tone: 'pending',
  },
  {
    label: 'Link tải chính thức',
    detail: 'Nguồn phát hành được xác nhận',
    value: 'Chưa cấu hình',
    tone: 'pending',
  },
  {
    label: 'Kiểm tra phiên bản',
    detail: 'Đối chiếu phiên bản trước khi cài',
    value: 'Dự kiến',
    tone: 'planned',
  },
  {
    label: 'Xác minh checksum',
    detail: 'Kiểm tra tính toàn vẹn của file',
    value: 'Dự kiến',
    tone: 'planned',
  },
  {
    label: 'Tài liệu hướng dẫn',
    detail: 'Nội dung trợ giúp bằng tiếng Việt',
    value: 'Dự kiến bổ sung',
    tone: 'planned',
  },
]

const futureWorkflow = [
  {
    title: 'Tải Thavyn Installer',
    detail: 'Chỉ từ nguồn chính thức sau khi sản phẩm được phát hành.',
  },
  {
    title: 'Mở ứng dụng Thavyn',
    detail: 'Xem trạng thái phiên bản và các nội dung được cung cấp.',
  },
  {
    title: 'Chọn bộ cài cần thiết',
    detail: 'Chọn đúng nội dung theo hướng dẫn của giáo viên.',
  },
  {
    title: 'Kiểm tra rồi cài đặt',
    detail: 'Xác minh phiên bản, checksum và làm theo từng bước.',
  },
]

const plannedSupport: SupportIssue[] = [
  {
    title: 'Không tải được file',
    detail:
      'Dự kiến hướng dẫn kiểm tra kết nối, dung lượng trống và nguồn tải trước khi thử lại.',
  },
  {
    title: 'Windows cảnh báo file tải về',
    detail:
      'Dự kiến giải thích cảnh báo và cách xác nhận đúng nguồn phát hành, không hướng dẫn bỏ qua bảo vệ một cách tùy tiện.',
  },
  {
    title: 'Không biết nên chọn phiên bản nào',
    detail:
      'Dự kiến đối chiếu phiên bản Windows và yêu cầu của phần mềm học trước khi cài.',
  },
  {
    title: 'Cài đặt xong nhưng app học không mở được',
    detail:
      'Dự kiến cung cấp các bước kiểm tra cơ bản và thời điểm cần liên hệ hỗ trợ viên.',
  },
  {
    title: 'Thiếu dữ liệu hoặc lỗi phiên bản',
    detail:
      'Dự kiến kiểm tra phiên bản hiện có, dữ liệu cần thiết và tính toàn vẹn của bộ cài.',
  },
]

function Reveal({
  children,
  className = '',
  delay = 0,
  as: Tag = 'div',
}: {
  children: ReactNode
  className?: string
  delay?: number
  as?: 'div' | 'article' | 'li'
}) {
  const ref = useRef<HTMLElement | null>(null)

  useEffect(() => {
    const element = ref.current
    if (!element) return

    const reduceMotion = window.matchMedia(
      '(prefers-reduced-motion: reduce)',
    ).matches

    if (reduceMotion || !('IntersectionObserver' in window)) {
      element.classList.add('is-visible')
      return
    }

    const observer = new IntersectionObserver(
      ([entry]) => {
        if (entry.isIntersecting) {
          element.classList.add('is-visible')
          observer.unobserve(element)
        }
      },
      { threshold: 0.14 },
    )

    observer.observe(element)
    return () => observer.disconnect()
  }, [])

  return (
    <Tag
      ref={(element: HTMLElement | null) => {
        ref.current = element
      }}
      className={`reveal ${className}`.trim()}
      style={{ '--reveal-delay': `${delay}ms` } as CSSProperties}
    >
      {children}
    </Tag>
  )
}

function SectionHeading({
  id,
  eyebrow,
  title,
  description,
}: {
  id: string
  eyebrow?: string
  title: string
  description: string
}) {
  return (
    <div className="section-heading">
      {eyebrow ? <p className="eyebrow">{eyebrow}</p> : null}
      <h2 id={id}>{title}</h2>
      <p>{description}</p>
    </div>
  )
}

function StatusBadge({
  children,
  tone = 'planned',
}: {
  children: string
  tone?: ProjectStatus['tone']
}) {
  return <span className={`status-badge status-${tone}`}>{children}</span>
}

function AppPreview() {
  const modules = [
    ['Kiểm tra phiên bản', 'Dự kiến'],
    ['Xác minh checksum', 'Dự kiến'],
    ['Hướng dẫn cài đặt', 'Dự kiến'],
    ['Xử lý lỗi thường gặp', 'Dự kiến'],
  ]

  return (
    <div className="preview-wrap">
      <div className="preview-caption">
        <span>Minh họa sản phẩm tương lai</span>
        <span aria-hidden="true">Windows utility concept</span>
      </div>

      <div className="app-window" aria-label="Bản minh họa Thavyn Installer">
        <div className="window-titlebar">
          <div className="window-app-name">
            <span className="window-logo" aria-hidden="true">
              T
            </span>
            <span>Thavyn Installer</span>
          </div>
          <div className="window-controls" aria-hidden="true">
            <span>−</span>
            <span>□</span>
            <span>×</span>
          </div>
        </div>

        <div className="window-shell">
          <aside className="window-sidebar" aria-label="Điều hướng minh họa">
            <span className="sidebar-item is-current">Tổng quan</span>
            <span className="sidebar-item">Bộ cài</span>
            <span className="sidebar-item">Hướng dẫn</span>
            <span className="sidebar-item">Hỗ trợ</span>
          </aside>

          <div className="window-body">
            <div className="window-heading">
              <div>
                <span className="window-kicker">Tổng quan ứng dụng</span>
                <h2>Thavyn Installer</h2>
                <p>Phiên bản: Chưa phát hành</p>
              </div>
              <StatusBadge tone="pending">Chưa phát hành</StatusBadge>
            </div>

            <div className="planning-track" aria-label="Tiến độ minh họa: đang lập kế hoạch">
              <div className="planning-track-copy">
                <span>Tiến độ sản phẩm</span>
                <strong>Đang lập kế hoạch</strong>
              </div>
              <div className="planning-segments" aria-hidden="true">
                <span className="is-active" />
                <span />
                <span />
                <span />
              </div>
            </div>

            <div className="module-list" aria-label="Các mô-đun dự kiến">
              {modules.map(([label, status], index) => (
                <div className="module-row" key={label}>
                  <span className="module-symbol" aria-hidden="true">
                    {String(index + 1).padStart(2, '0')}
                  </span>
                  <div>
                    <strong>{label}</strong>
                    <small>Chức năng chưa khả dụng</small>
                  </div>
                  <span className="module-status">{status}</span>
                </div>
              ))}
            </div>

            <div className="window-notice">
              <span className="notice-symbol" aria-hidden="true">
                i
              </span>
              <p>
                Đây là bản minh họa. Ứng dụng WinUI 3 và bộ cài chưa được phát
                hành.
              </p>
            </div>
          </div>
        </div>

        <div className="window-statusbar">
          <span>
            <i aria-hidden="true" />
            Chưa kết nối nguồn phát hành
          </span>
          <strong>Không có bản tải xuống</strong>
        </div>
      </div>
    </div>
  )
}

function IssueDisclosure({
  issue,
  index,
}: {
  issue: SupportIssue
  index: number
}) {
  const [isOpen, setIsOpen] = useState(false)
  const panelId = `issue-panel-${index}`

  return (
    <li className={isOpen ? 'is-open' : ''}>
      <button
        type="button"
        aria-expanded={isOpen}
        aria-controls={panelId}
        onClick={() => setIsOpen((current) => !current)}
      >
        <span className="issue-index">{String(index + 1).padStart(2, '0')}</span>
        <span className="issue-title">{issue.title}</span>
        <StatusBadge>Dự kiến hỗ trợ</StatusBadge>
        <span className="disclosure-mark" aria-hidden="true">
          <i />
          <i />
        </span>
      </button>
      <div
        className="issue-panel"
        id={panelId}
        role="region"
        aria-label={`Thông tin dự kiến cho lỗi: ${issue.title}`}
        aria-hidden={!isOpen}
        inert={!isOpen}
      >
        <div>
          <p>{issue.detail}</p>
        </div>
      </div>
    </li>
  )
}

function App() {
  return (
    <>
      <header className="site-header">
        <div className="container header-inner">
          <a
            className="brand"
            href="#dau-trang"
            aria-label="Thavyn Installer, về đầu trang"
          >
            <span className="brand-mark" aria-hidden="true">
              T
            </span>
            <span className="brand-copy">
              <strong>Thavyn</strong>
              <small>Installer project</small>
            </span>
          </a>

          <nav aria-label="Điều hướng chính">
            <a href="#tinh-nang">Mục tiêu</a>
            <a href="#trang-thai">Trạng thái</a>
            <a href="#quy-trinh">Quy trình</a>
            <a className="nav-support" href="#ho-tro">
              Hỗ trợ
            </a>
          </nav>
        </div>
      </header>

      <main id="dau-trang">
        <section className="hero" aria-labelledby="hero-title">
          <div className="hero-grid" aria-hidden="true" />
          <div className="container hero-layout">
            <Reveal className="hero-copy">
              <StatusBadge tone="pending">Chưa phát hành</StatusBadge>
              <h1 id="hero-title">Thavyn Installer</h1>
              <p className="hero-subtitle">
                Ứng dụng cài đặt và hỗ trợ học viên học lái xe
              </p>
              <p className="hero-description">
                Một tiện ích Windows đang được lên kế hoạch để giúp học viên tải
                đúng phần mềm, cài đặt theo hướng dẫn và xử lý sự cố an toàn
                hơn.
              </p>
              <div className="hero-actions">
                <a className="button button-primary" href="#trang-thai">
                  Xem trạng thái dự án
                </a>
                <a className="button button-secondary" href="#tinh-nang">
                  Xem phạm vi dự kiến
                </a>
              </div>
              <div className="release-note">
                <span className="release-indicator" aria-hidden="true" />
                <div>
                  <strong>Thông tin hiện tại</strong>
                  <span>
                    Chưa có ứng dụng, bộ cài hoặc liên kết tải chính thức.
                  </span>
                </div>
              </div>
            </Reveal>

            <Reveal className="preview-column" delay={100}>
              <AppPreview />
            </Reveal>
          </div>
        </section>

        <section
          className="section capabilities-section"
          id="tinh-nang"
          aria-labelledby="features-title"
        >
          <div className="container">
            <Reveal>
              <SectionHeading
                id="features-title"
                eyebrow="Phạm vi dự kiến"
                title="Một tiện ích, bốn nhóm hỗ trợ"
                description="Thavyn Installer được định hướng như một điểm bắt đầu rõ ràng cho việc tải, kiểm tra, cài đặt và xử lý lỗi cơ bản."
              />
            </Reveal>

            <div className="feature-grid">
              {plannedFeatures.map((feature, index) => (
                <Reveal
                  as="article"
                  className="feature-card"
                  key={feature.code}
                  delay={index * 70}
                >
                  <div className="feature-meta">
                    <span className="feature-code">{feature.code}</span>
                    <StatusBadge>Dự kiến</StatusBadge>
                  </div>
                  <div>
                    <p className="feature-module">{feature.module}</p>
                    <h3>{feature.title}</h3>
                    <p>{feature.description}</p>
                  </div>
                  <span className="availability">
                    <i aria-hidden="true" />
                    Chưa phát hành
                  </span>
                </Reveal>
              ))}
            </div>
          </div>
        </section>

        <section
          className="section status-section"
          id="trang-thai"
          aria-labelledby="status-title"
        >
          <div className="container status-layout">
            <Reveal className="status-intro">
              <SectionHeading
                id="status-title"
                eyebrow="Tiến độ dự án"
                title="Trạng thái hiện tại"
                description="Chỉ website giới thiệu đang được thực hiện. Các hạng mục sản phẩm còn lại chưa sẵn sàng để sử dụng."
              />
              <div className="status-summary">
                <span className="summary-signal" aria-hidden="true" />
                <div>
                  <strong>Giai đoạn hiện tại</strong>
                  <p>Đang hoàn thiện thông tin và định hướng sản phẩm.</p>
                </div>
              </div>
            </Reveal>

            <Reveal className="status-board-wrap" delay={90}>
              <div className="status-board" aria-label="Bảng trạng thái dự án">
                <div className="status-board-header">
                  <span>Hạng mục dự án</span>
                  <span>Trạng thái</span>
                </div>
                {projectStatuses.map((item) => (
                  <div className="status-row" key={item.label}>
                    <span className={`row-signal signal-${item.tone}`} aria-hidden="true" />
                    <div>
                      <strong>{item.label}</strong>
                      <small>{item.detail}</small>
                    </div>
                    <StatusBadge tone={item.tone}>{item.value}</StatusBadge>
                  </div>
                ))}
              </div>
            </Reveal>
          </div>
        </section>

        <section
          className="section workflow-section"
          id="quy-trinh"
          aria-labelledby="workflow-title"
        >
          <div className="container">
            <Reveal>
              <SectionHeading
                id="workflow-title"
                title="Quy trình sử dụng trong tương lai"
                description="Luồng dưới đây chỉ mô tả mục tiêu sản phẩm sau khi Thavyn Installer được xây dựng và phát hành chính thức."
              />
            </Reveal>

            <ol className="workflow-list">
              {futureWorkflow.map((step, index) => (
                <Reveal as="li" key={step.title} delay={index * 70}>
                  <div className="workflow-index">
                    <span>{String(index + 1).padStart(2, '0')}</span>
                  </div>
                  <div className="workflow-copy">
                    <span className="workflow-state">Dự kiến</span>
                    <h3>{step.title}</h3>
                    <p>{step.detail}</p>
                  </div>
                </Reveal>
              ))}
            </ol>
          </div>
        </section>

        <section
          className="section support-scope-section"
          aria-labelledby="support-scope-title"
        >
          <div className="container support-scope-layout">
            <Reveal className="support-intro">
              <SectionHeading
                id="support-scope-title"
                eyebrow="Trợ giúp dự kiến"
                title="Các lỗi Thavyn hướng tới hỗ trợ"
                description="Mở từng mục để xem phạm vi hướng dẫn dự kiến. Đây chưa phải tính năng đang hoạt động."
              />
              <p className="disclosure-hint">
                Các mục có thể mở bằng chuột, thao tác chạm hoặc bàn phím.
              </p>
            </Reveal>

            <Reveal className="issue-list-wrap" delay={90}>
              <ul className="issue-list">
                {plannedSupport.map((issue, index) => (
                  <IssueDisclosure issue={issue} index={index} key={issue.title} />
                ))}
              </ul>
            </Reveal>
          </div>
        </section>

        <section className="section safety-section" aria-labelledby="safety-title">
          <div className="container safety-layout">
            <Reveal className="safety-heading">
              <div className="security-mark" aria-hidden="true">
                <span>SHA</span>
                <strong>256</strong>
              </div>
              <p className="eyebrow">Nguyên tắc an toàn</p>
              <h2 id="safety-title">Tin cậy trước khi cài đặt</h2>
              <p>
                Thavyn được định hướng như một công cụ hỗ trợ an toàn, không
                phải nguồn chia sẻ file không kiểm soát.
              </p>
            </Reveal>

            <Reveal className="safety-panel" delay={90}>
              <div className="checksum-preview" aria-label="Minh họa xác minh checksum dự kiến">
                <div>
                  <span>Xác minh checksum</span>
                  <StatusBadge>Dự kiến</StatusBadge>
                </div>
                <code>SHA-256 · Chưa có dữ liệu phát hành</code>
              </div>
              <ul className="safety-list">
                <li>Chỉ tải Thavyn từ nguồn chính thức.</li>
                <li>Không tự tải file từ liên kết lạ.</li>
                <li>Không chia sẻ tài khoản hoặc mã cá nhân nếu không cần thiết.</li>
                <li>
                  Phiên bản tương lai nên kiểm tra phiên bản và checksum trước
                  khi cài.
                </li>
              </ul>
            </Reveal>
          </div>
        </section>

        <section
          className="section contact-section"
          id="ho-tro"
          aria-labelledby="contact-title"
        >
          <div className="container">
            <Reveal className="contact-panel">
              <div>
                <p className="eyebrow">Thông tin hỗ trợ</p>
                <h2 id="contact-title">Thavyn chưa phát hành</h2>
                <p>
                  Khi cần trợ giúp ở thời điểm hiện tại, học viên nên liên hệ
                  giáo viên hoặc hỗ trợ viên đang phụ trách.
                </p>
              </div>
              <div className="contact-placeholder">
                <span className="contact-state" aria-hidden="true" />
                <div>
                  <span>Liên hệ chính thức</span>
                  <strong>Chưa cấu hình</strong>
                  <p>Không có số điện thoại, URL riêng tư hoặc link tải tại đây.</p>
                </div>
              </div>
            </Reveal>
          </div>
        </section>
      </main>

      <footer>
        <div className="container footer-inner">
          <div>
            <strong>Thavyn Installer</strong>
            <p>Dự án tiện ích hỗ trợ học viên học lái xe tại Việt Nam.</p>
          </div>
          <div className="footer-status">
            <span>Trạng thái sản phẩm</span>
            <strong>Chưa phát hành</strong>
          </div>
        </div>
      </footer>
    </>
  )
}

export default App
