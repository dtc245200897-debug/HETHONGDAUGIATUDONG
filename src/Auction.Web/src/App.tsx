import {
  Activity,
  ArrowDownWideNarrow,
  ArrowLeft,
  ArrowRight,
  ArrowUpRight,
  Check,
  ChevronDown,
  CircleHelp,
  Clock3,
  Gavel,
  Grid2X2,
  Heart,
  LayoutDashboard,
  LoaderCircle,
  LogIn,
  Menu,
  Package,
  Plus,
  Search,
  Shield,
  SlidersHorizontal,
  Sparkles,
  Tag,
  User,
  UserPlus,
  Users,
  Wifi,
  WifiOff,
  X
} from "lucide-react";
import {
  HubConnectionBuilder,
  HubConnectionState,
  type HubConnection
} from "@microsoft/signalr";
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type FormEvent,
  type ReactNode
} from "react";
import {
  Link,
  NavLink,
  Route,
  Routes,
  useNavigate,
  useParams,
  useSearchParams
} from "react-router-dom";
import { auctionApi, getErrorMessage } from "./api";
import type {
  AuctionDetail,
  AuctionEndedUpdate,
  AuctionSummary,
  Bid,
  BidPlacedUpdate
} from "./types";

const DEMO_BIDDER_ID = import.meta.env.VITE_DEMO_BIDDER_ID ?? "";
const DEMO_SELLER_ID = import.meta.env.VITE_DEMO_SELLER_ID ?? "";

interface ToastMessage {
  id: number;
  title: string;
  description?: string;
  type: "success" | "error" | "info";
}

interface AppContextValue {
  auctions: AuctionSummary[];
  auctionsLoading: boolean;
  refreshAuctions: () => Promise<void>;
  showToast: (toast: Omit<ToastMessage, "id">) => void;
}

const AppContext = createContext<AppContextValue | null>(null);

function useApp() {
  const context = useContext(AppContext);
  if (!context) throw new Error("App context is unavailable.");
  return context;
}

function formatMoney(value: number) {
  return new Intl.NumberFormat("vi-VN", {
    style: "currency",
    currency: "VND",
    maximumFractionDigits: 0
  }).format(value);
}

function formatDate(value: string) {
  return new Intl.DateTimeFormat("vi-VN", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit"
  }).format(new Date(value));
}

function formatRemaining(milliseconds: number) {
  if (milliseconds <= 0) return "Đã kết thúc";
  const hours = Math.floor(milliseconds / 3_600_000);
  const minutes = Math.floor((milliseconds % 3_600_000) / 60_000);
  const seconds = Math.floor((milliseconds % 60_000) / 1_000);
  if (hours >= 24) return `${Math.floor(hours / 24)} ngày ${hours % 24} giờ`;
  if (hours > 0) return `${hours} giờ ${minutes} phút`;
  return `${minutes} phút ${seconds.toString().padStart(2, "0")} giây`;
}

function statusLabel(status: string) {
  switch (status.toLowerCase()) {
    case "active":
      return "Đang diễn ra";
    case "scheduled":
      return "Sắp diễn ra";
    case "closed":
      return "Đã kết thúc";
    default:
      return status;
  }
}

function effectiveStatus(status: string, endTime: string) {
  return new Date(endTime).getTime() <= Date.now() ? "Closed" : status;
}

function useCountdown(endTime: string) {
  const [now, setNow] = useState(Date.now());
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 1_000);
    return () => window.clearInterval(timer);
  }, []);
  return formatRemaining(new Date(endTime).getTime() - now);
}

function CountdownText({ endTime }: { endTime: string }) {
  return <>{useCountdown(endTime)}</>;
}

function App() {
  const [auctions, setAuctions] = useState<AuctionSummary[]>([]);
  const [auctionsLoading, setAuctionsLoading] = useState(true);
  const [toasts, setToasts] = useState<ToastMessage[]>([]);

  const refreshAuctions = useCallback(async () => {
    setAuctionsLoading(true);
    try {
      setAuctions(await auctionApi.getAuctions());
    } finally {
      setAuctionsLoading(false);
    }
  }, []);

  const showToast = useCallback((toast: Omit<ToastMessage, "id">) => {
    const id = Date.now() + Math.random();
    setToasts((current) => [...current, { ...toast, id }]);
    window.setTimeout(
      () => setToasts((current) => current.filter((item) => item.id !== id)),
      4_500
    );
  }, []);

  useEffect(() => {
    void refreshAuctions().catch((error: unknown) => {
      showToast({ type: "error", title: "Không tải được dữ liệu", description: getErrorMessage(error) });
    });
  }, [refreshAuctions, showToast]);

  const contextValue = useMemo(
    () => ({ auctions, auctionsLoading, refreshAuctions, showToast }),
    [auctions, auctionsLoading, refreshAuctions, showToast]
  );

  return (
    <AppContext.Provider value={contextValue}>
      <div className="app-shell">
        <Sidebar />
        <div className="app-main">
          <Topbar />
          <main className="page-content">
            <Routes>
              <Route path="/" element={<HomePage />} />
              <Route path="/auctions/:id" element={<AuctionDetailPage />} />
              <Route path="/dang-ky" element={<AuthPage mode="register" />} />
              <Route path="/dang-nhap" element={<AuthPage mode="login" />} />
              <Route path="/nguoi-ban" element={<SellerPage />} />
              <Route path="/quan-tri" element={<AdminPage />} />
              <Route path="*" element={<NotFoundPage />} />
            </Routes>
          </main>
        </div>
      </div>
      <ToastStack toasts={toasts} />
    </AppContext.Provider>
  );
}

function Sidebar() {
  const [open, setOpen] = useState(false);
  const links = [
    { to: "/", label: "Khám phá", icon: Grid2X2, end: true },
    { to: "/nguoi-ban", label: "Kênh người bán", icon: Tag },
    { to: "/quan-tri", label: "Quản trị", icon: Shield }
  ];

  return (
    <>
      <button className="mobile-menu" onClick={() => setOpen(!open)} aria-label="Mở menu">
        {open ? <X size={20} /> : <Menu size={20} />}
      </button>
      {open && <button className="sidebar-backdrop" onClick={() => setOpen(false)} aria-label="Đóng menu" />}
      <aside className={`sidebar ${open ? "sidebar-open" : ""}`}>
        <Link className="brand" to="/" onClick={() => setOpen(false)}>
          <span className="brand-mark"><Gavel size={20} strokeWidth={2.5} /></span>
          <span className="brand-name">đấu giá<span>việt</span></span>
        </Link>
        <div className="sidebar-label">KHÔNG GIAN</div>
        <nav className="side-nav">
          {links.map(({ to, label, icon: Icon, end }) => (
            <NavLink
              key={to}
              to={to}
              end={end}
              className={({ isActive }) => `nav-link ${isActive ? "nav-link-active" : ""}`}
              onClick={() => setOpen(false)}
            >
              <Icon size={18} />
              <span>{label}</span>
              {label === "Khám phá" && <span className="nav-indicator" />}
            </NavLink>
          ))}
        </nav>
        <div className="sidebar-promo">
          <div className="promo-icon"><Sparkles size={18} /></div>
          <strong>Món đồ của bạn xứng đáng có một chủ nhân mới.</strong>
          <Link to="/nguoi-ban">Bắt đầu bán <ArrowRight size={14} /></Link>
        </div>
        <div className="sidebar-bottom">
          <div className="help-line"><CircleHelp size={17} /> Trung tâm trợ giúp</div>
          <span className="version-label">ONLINE AUCTION · 1.0</span>
        </div>
      </aside>
    </>
  );
}

function Topbar() {
  const [query, setQuery] = useState("");
  const navigate = useNavigate();
  return (
    <header className="topbar">
      <div className="breadcrumb"><span>Đấu Giá Việt</span><span className="crumb-slash">/</span><strong>Thị trường</strong></div>
      <div className="topbar-actions">
        <form className="search-box" onSubmit={(event) => { event.preventDefault(); navigate(`/?q=${encodeURIComponent(query.trim())}`); }}>
          <Search size={16} />
          <input
            aria-label="Tìm sản phẩm"
            placeholder="Tìm sản phẩm đấu giá..."
            value={query}
            onChange={(event) => setQuery(event.target.value)}
          />
          <kbd>⌘ K</kbd>
        </form>
        <Link className="topbar-login" to="/dang-nhap"><User size={17} /><span>Đăng nhập</span></Link>
      </div>
    </header>
  );
}

function HomePage() {
  const { auctions, auctionsLoading, refreshAuctions } = useApp();
  const [searchParams] = useSearchParams();
  const searchQuery = searchParams.get("q")?.trim().toLocaleLowerCase("vi-VN") ?? "";
  const [filter, setFilter] = useState("Tất cả");
  const [sortNewest, setSortNewest] = useState(true);
  const [pageError, setPageError] = useState("");

  const visibleAuctions = useMemo(() => {
    const filtered = auctions.filter((auction) => {
      if (searchQuery && !auction.productName.toLocaleLowerCase("vi-VN").includes(searchQuery)) return false;
      const state = effectiveStatus(auction.status, auction.endTime).toLowerCase();
      if (filter === "Đang diễn ra") return state === "active";
      if (filter === "Sắp diễn ra") return state === "scheduled";
      return true;
    });
    return [...filtered].sort((a, b) =>
      sortNewest
        ? new Date(a.endTime).getTime() - new Date(b.endTime).getTime()
        : b.currentPrice - a.currentPrice
    );
  }, [auctions, filter, searchQuery, sortNewest]);

  useEffect(() => {
    setPageError("");
    void refreshAuctions().catch((error: unknown) => setPageError(getErrorMessage(error)));
  }, [refreshAuctions]);

  const activeCount = auctions.filter((item) => effectiveStatus(item.status, item.endTime).toLowerCase() === "active").length;
  const nextAuction = visibleAuctions[0];

  return (
    <>
      <section className="hero-panel">
        <div className="hero-copy">
          <div className="eyebrow"><span className="eyebrow-dot" /> SÀN ĐẤU GIÁ TRỰC TUYẾN</div>
          <h1>Món đồ độc đáo.<br /><span>Một cuộc trả giá.</span></h1>
          <p>Khám phá những món đồ đáng sưu tầm. Đưa ra mức giá của bạn và để cuộc đấu bắt đầu.</p>
          <a className="button button-dark hero-cta" href="#auction-list">Khám phá phiên đấu <ArrowRight size={16} /></a>
          <div className="hero-proof"><span className="proof-check"><Check size={12} /></span><span>Giá đấu cập nhật trực tiếp từ hệ thống</span></div>
        </div>
        <div className="hero-art" aria-hidden="true">
          <div className="hero-orbit orbit-one" /><div className="hero-orbit orbit-two" />
          <div className="hero-sun" />
          <div className="hero-cube"><div className="cube-top" /><div className="cube-front"><Gavel size={78} strokeWidth={1.3} /></div><div className="cube-side" /></div>
          <div className="floating-tag"><span>ĐANG ĐẤU GIÁ</span><strong>{activeCount.toString().padStart(2, "0")} <small>phiên</small></strong></div>
          <div className="floating-price"><span>Giá đang dẫn</span><strong>{nextAuction ? formatMoney(nextAuction.currentPrice) : "—"}</strong><i><ArrowUpRight size={13} /> Trực tiếp</i></div>
        </div>
        <div className="hero-index">01 <span>/</span> 04</div>
      </section>

      <section className="stats-strip">
        <div><span className="stat-icon stat-violet"><Activity size={17} /></span><strong>{auctionsLoading ? "—" : auctions.length}</strong><span>phiên đấu giá</span></div>
        <div><span className="stat-icon stat-green"><span className="tiny-live" /></span><strong>{auctionsLoading ? "—" : activeCount}</strong><span>đang diễn ra</span></div>
        <div className="stats-note"><span className="live-pulse" /> Dữ liệu trực tiếp từ sàn đấu giá</div>
      </section>

      <section className="auction-section" id="auction-list">
        <div className="section-heading">
          <div><div className="section-kicker">LỰA CHỌN HÔM NAY</div><h2>Phiên đấu giá <span>nổi bật</span></h2></div>
          <button className="text-link" onClick={() => document.getElementById("auction-list")?.scrollIntoView({ behavior: "smooth" })}>Xem tất cả <ArrowRight size={15} /></button>
        </div>
        <div className="toolbar">
          <div className="filter-pills">
            {["Tất cả", "Đang diễn ra", "Sắp diễn ra"].map((item) => (
              <button key={item} className={`filter-pill ${filter === item ? "filter-active" : ""}`} onClick={() => setFilter(item)}>{item}</button>
            ))}
          </div>
          <button className="sort-button" onClick={() => setSortNewest(!sortNewest)}>
            <ArrowDownWideNarrow size={16} /> {sortNewest ? "Sắp kết thúc" : "Giá cao nhất"} <ChevronDown size={14} />
          </button>
        </div>

        {pageError && <ErrorBanner message={pageError} action={refreshAuctions} />}
        {auctionsLoading && auctions.length === 0 ? (
          <LoadingState message="Đang tải các phiên đấu giá..." />
        ) : visibleAuctions.length === 0 ? (
          <EmptyState title="Chưa có phiên đấu giá" detail="Hiện chưa có phiên nào phù hợp bộ lọc này." />
        ) : (
          <div className="auction-grid">
            {visibleAuctions.map((auction, index) => <AuctionCard key={auction.id} auction={auction} index={index} />)}
          </div>
        )}
        {visibleAuctions.length > 0 && <div className="list-footer"><span>Đang hiển thị <strong>{visibleAuctions.length}</strong> phiên từ hệ thống</span><button className="button button-outline" onClick={() => void refreshAuctions()}>Tải lại danh sách <ArrowRight size={15} /></button></div>}
      </section>
    </>
  );
}

const cardAccents = ["art-lilac", "art-peach", "art-sage", "art-blue", "art-yellow"];

function AuctionCard({ auction, index }: { auction: AuctionSummary; index: number }) {
  const countdown = useCountdown(auction.endTime);
  const auctionStatus = effectiveStatus(auction.status, auction.endTime);
  return (
    <Link className="auction-card" to={`/auctions/${auction.id}`}>
      <div className={`card-art ${cardAccents[index % cardAccents.length]}`}>
        <div className="art-shape art-shape-back" />
        <div className="art-shape art-shape-front"><Package size={45} strokeWidth={1.15} /></div>
        <div className="art-glint" />
        <span className={`status-badge ${auctionStatus.toLowerCase()}`}>
          {auctionStatus.toLowerCase() === "active" && <i />}
          {statusLabel(auctionStatus)}
        </span>
        <button className="favorite-button" onClick={(event) => event.preventDefault()} aria-label="Yêu thích"><Heart size={16} /></button>
        <span className="card-art-index">#{String(index + 1).padStart(2, "0")}</span>
      </div>
      <div className="card-body">
        <div className="card-meta"><span>PHIÊN #{auction.id.slice(0, 8).toUpperCase()}</span><span><Clock3 size={12} /> {countdown}</span></div>
        <h3>{auction.productName}</h3>
        <div className="card-price-row"><div><span>GIÁ HIỆN TẠI</span><strong>{formatMoney(auction.currentPrice)}</strong></div><span className="card-open"><ArrowUpRight size={17} /></span></div>
        <div className="card-bottom"><span>Kết thúc {formatDate(auction.endTime)}</span><span>Chi tiết <ArrowRight size={13} /></span></div>
      </div>
    </Link>
  );
}

function AuctionDetailPage() {
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const { showToast } = useApp();
  const [auction, setAuction] = useState<AuctionDetail | null>(null);
  const [bids, setBids] = useState<Bid[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [amount, setAmount] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [connectionState, setConnectionState] = useState<"connecting" | "connected" | "reconnecting" | "disconnected">("connecting");
  const [endedNotice, setEndedNotice] = useState<AuctionEndedUpdate | null>(null);
  const [hasEnded, setHasEnded] = useState(false);
  const bidderId = DEMO_BIDDER_ID;
  const auctionStatus = auction
    ? hasEnded ? "Closed" : effectiveStatus(auction.status, auction.endTime)
    : "";

  const reload = useCallback(async () => {
    const [auctionResult, bidResult] = await Promise.all([
      auctionApi.getAuction(id),
      auctionApi.getBids(id)
    ]);
    setAuction(auctionResult);
    setBids(bidResult);
    setAmount((auctionResult.currentPrice + 1).toString());
  }, [id]);

  useEffect(() => {
    let active = true;
    setLoading(true);
    void reload()
      .catch((cause: unknown) => {
        if (active) setError(getErrorMessage(cause));
      })
      .finally(() => active && setLoading(false));
    return () => { active = false; };
  }, [reload]);

  useEffect(() => {
    if (!auction) return;
    const remaining = new Date(auction.endTime).getTime() - Date.now();
    if (remaining <= 0) {
      setHasEnded(true);
      return;
    }
    setHasEnded(false);
    const timer = window.setTimeout(() => setHasEnded(true), remaining);
    return () => window.clearTimeout(timer);
  }, [auction?.endTime]);

  useEffect(() => {
    if (!id) return;
    let disposed = false;
    let connection: HubConnection | undefined;
    const connect = async () => {
      connection = new HubConnectionBuilder()
        .withUrl("/hubs/auctions")
        .withAutomaticReconnect()
        .build();
      const startConnection = async () => {
        while (!disposed) {
          try {
            if (connection?.state === HubConnectionState.Disconnected) {
              await connection.start();
              if (!disposed) {
                await connection.invoke("JoinAuction", id);
                setConnectionState("connected");
              }
            }
            return;
          } catch {
            if (!disposed) {
              setConnectionState("disconnected");
              await new Promise((resolve) => window.setTimeout(resolve, 3_000));
            }
          }
        }
      };
      connection.onreconnecting(() => !disposed && setConnectionState("reconnecting"));
      connection.onreconnected(async () => {
        if (disposed || !connection) return;
        await connection.invoke("JoinAuction", id);
        setConnectionState("connected");
      });
      connection.onclose(() => {
        if (!disposed) {
          setConnectionState("disconnected");
          void startConnection();
        }
      });
      connection.on("ReceiveNewBid", (update: BidPlacedUpdate) => {
        if (update.auctionId !== id) return;
        setAuction((current) => current ? { ...current, currentPrice: update.currentPrice } : current);
        setBids((current) => [
          {
            id: update.bidId,
            auctionId: update.auctionId,
            bidderId: update.bidderId,
            bidderName: update.bidderName,
            amount: update.amount,
            createdAt: update.createdAt,
            status: "Accepted"
          },
          ...current.filter((bid) => bid.id !== update.bidId)
        ]);
        setAmount((update.currentPrice + 1).toString());
      });
      connection.on("AuctionUpdated", (update: { auctionId: string; currentPrice: number }) => {
        if (update.auctionId === id) {
          setAuction((current) => current ? { ...current, currentPrice: update.currentPrice } : current);
        }
      });
      connection.on("AuctionEnded", (update: AuctionEndedUpdate) => {
        if (update.auctionId === id) {
          setEndedNotice(update);
          setAuction((current) => current ? { ...current, status: "Closed", winnerId: update.winnerId } : current);
        }
      });

      await startConnection();
    };
    void connect();
    return () => {
      disposed = true;
      if (connection?.state === HubConnectionState.Connected) {
        void connection.invoke("LeaveAuction", id).finally(() => connection?.stop());
      } else {
        void connection?.stop();
      }
    };
  }, [id]);

  async function submitBid(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!auction) return;
    if (!bidderId) {
      showToast({ type: "error", title: "Chưa cấu hình tài khoản đấu giá", description: "Hãy thiết lập VITE_DEMO_BIDDER_ID cho frontend Development." });
      return;
    }
    const parsedAmount = Number(amount);
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      showToast({ type: "error", title: "Mức giá không hợp lệ", description: "Vui lòng nhập số tiền lớn hơn 0." });
      return;
    }
    setSubmitting(true);
    try {
      const bid = await auctionApi.placeBid(id, bidderId, parsedAmount);
      setAuction((current) => current ? { ...current, currentPrice: bid.amount } : current);
      setBids((current) => [bid, ...current.filter((item) => item.id !== bid.id)]);
      setAmount((bid.amount + 1).toString());
      showToast({ type: "success", title: "Đặt giá thành công", description: `Mức giá ${formatMoney(bid.amount)} đã được ghi nhận.` });
    } catch (cause) {
      const message = getErrorMessage(cause);
      const minimum = (cause as Error & { minimumAllowedBid?: number }).minimumAllowedBid;
      showToast({
        type: "error",
        title: "Không thể đặt giá",
        description: minimum ? `${message} Mức giá tối thiểu: ${formatMoney(minimum)}.` : message
      });
    } finally {
      setSubmitting(false);
    }
  }

  if (loading) return <LoadingState message="Đang tải thông tin phiên đấu giá..." />;
  if (error || !auction) return <ErrorBanner message={error || "Không tìm thấy phiên đấu giá."} action={() => void reload()} onBack={() => navigate(-1)} />;

  const leader = bids[0];
  return (
    <div className="detail-page">
      <button className="back-link" onClick={() => navigate(-1)}><ArrowLeft size={16} /> Quay lại danh sách</button>
      <div className="detail-layout">
        <div className="detail-main">
          <div className={`detail-image ${cardAccents[auction.product.id.charCodeAt(0) % cardAccents.length]}`}>
            {auction.product.imageUrl ? (
              <img src={auction.product.imageUrl} alt={auction.product.name} onError={(event) => { event.currentTarget.style.display = "none"; }} />
            ) : <div className="detail-placeholder"><div className="detail-orbit" /><Package size={100} strokeWidth={1} /><span>CHƯA CÓ HÌNH ẢNH</span></div>}
            <span className={`status-badge ${auctionStatus.toLowerCase()}`}>{auctionStatus.toLowerCase() === "active" && <i />}{statusLabel(auctionStatus)}</span>
            <button className="image-favorite" aria-label="Yêu thích"><Heart size={19} /></button>
          </div>
          <div className="detail-product-heading">
            <div><div className="section-kicker">MÃ PHIÊN #{auction.id.slice(0, 8).toUpperCase()}</div><h1>{auction.product.name}</h1></div>
            <span className="connection-pill">
              {connectionState === "connected" ? <><Wifi size={14} /> Đang cập nhật</> : <><WifiOff size={14} /> {connectionState === "reconnecting" ? "Đang kết nối lại" : connectionState === "connecting" ? "Đang kết nối" : "Mất kết nối"}</>}
            </span>
          </div>
          <p className="product-description">{auction.product.description || "Người bán chưa cung cấp mô tả cho sản phẩm này."}</p>
          <div className="product-facts">
            <div><span>GIÁ KHỞI ĐIỂM</span><strong>{formatMoney(auction.product.startingPrice)}</strong></div>
            <div><span>NGƯỜI ĐANG DẪN ĐẦU</span><strong>{leader?.bidderName ?? "Chưa có lượt trả giá"}</strong></div>
            <div><span>KẾT THÚC LÚC</span><strong>{formatDate(auction.endTime)}</strong></div>
          </div>

          <section className="history-section">
            <div className="section-heading compact-heading"><div><div className="section-kicker">LỊCH SỬ CÔNG KHAI</div><h2>Lượt trả giá <span>({bids.length})</span></h2></div><SlidersHorizontal size={17} /></div>
            {bids.length === 0 ? <EmptyState title="Chưa có lượt trả giá" detail="Hãy là người đầu tiên đưa ra mức giá." /> : (
              <div className="bid-table">
                <div className="bid-table-head"><span>NGƯỜI ĐẶT GIÁ</span><span>THỜI GIAN</span><span>MỨC GIÁ</span></div>
                {bids.map((bid, index) => (
                  <div className="bid-row" key={bid.id}>
                    <span className="bid-person"><i className={`bid-avatar avatar-${index % 4}`}>{bid.bidderName.slice(0, 1).toUpperCase()}</i><span><strong>{bid.bidderName}</strong>{index === 0 && <small>Đang dẫn đầu</small>}</span></span>
                    <span className="bid-time">{formatDate(bid.createdAt)}</span>
                    <strong className="bid-amount">{formatMoney(bid.amount)}</strong>
                  </div>
                ))}
              </div>
            )}
          </section>
        </div>

        <aside className="bid-panel">
          <div className="bid-panel-top">          <span className="live-label">{auctionStatus.toLowerCase() === "active" ? <><i /> PHIÊN ĐANG MỞ</> : statusLabel(auctionStatus).toLocaleUpperCase("vi-VN")}</span><button aria-label="Đánh dấu yêu thích"><Heart size={17} /></button></div>
          <div className="panel-caption">GIÁ HIỆN TẠI</div>
          <div className="current-price">{formatMoney(auction.currentPrice)}</div>
          <div className="bid-activity"><span><Activity size={15} /> Giá được cập nhật trực tiếp</span><span className="activity-flare" /></div>
          <div className="countdown-box"><span><Clock3 size={16} /> THỜI GIAN CÒN LẠI</span><strong><CountdownText endTime={auction.endTime} /></strong></div>
          {endedNotice && <div className="inline-alert">Phiên đấu giá đã kết thúc lúc {formatDate(endedNotice.endedAt)}.</div>}
          {auctionStatus.toLowerCase() === "active" ? (
            <form className="bid-form" onSubmit={(event) => void submitBid(event)}>
              <label htmlFor="bid-amount">Giá bạn muốn đặt</label>
              <div className="amount-input"><input id="bid-amount" type="number" min={auction.currentPrice + 1} step="1" value={amount} onChange={(event) => setAmount(event.target.value)} required /><span>₫</span></div>
              <span className="minimum-hint">Giá tối thiểu tiếp theo: <strong>{formatMoney(auction.currentPrice + 1)}</strong></span>
              <button className="button button-dark bid-submit" type="submit" disabled={submitting}>
                {submitting ? <LoaderCircle className="spin" size={17} /> : <Gavel size={17} />}
                {submitting ? "Đang gửi..." : "Đặt giá ngay"}
              </button>
              <p className="terms-note"><Shield size={13} /> Mọi lượt đặt giá đều được xác thực trước khi ghi nhận.</p>
            </form>
          ) : <div className="closed-notice">Phiên đấu giá này hiện không nhận thêm lượt đặt giá.</div>}
          <div className="panel-bidder"><i><User size={16} /></i><span>Đang tham gia với<br /><strong>{bidderId ? `Tài khoản thử nghiệm · ${bidderId.slice(0, 8)}` : "Chưa cấu hình tài khoản"}</strong></span></div>
          <button className="how-it-works"><CircleHelp size={15} /> Cách thức đấu giá an toàn <ArrowUpRight size={13} /></button>
        </aside>
      </div>
    </div>
  );
}

function SellerPage() {
  const { auctions, refreshAuctions, showToast } = useApp();
  const [myAuctions, setMyAuctions] = useState<AuctionDetail[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [saving, setSaving] = useState(false);
  const [form, setForm] = useState({
    productName: "",
    productDescription: "",
    imageUrl: "",
    startingPrice: "",
    startTime: "",
    endTime: ""
  });

  const loadMyAuctions = useCallback(async () => {
    if (!DEMO_SELLER_ID) {
      setMyAuctions([]);
      return;
    }
    setLoading(true);
    try {
      const summaries = await auctionApi.getAuctions();
      const details = await Promise.all(summaries.map((auction) => auctionApi.getAuction(auction.id)));
      setMyAuctions(details.filter((auction) => auction.product.sellerId === DEMO_SELLER_ID));
      setError("");
    } catch (cause) {
      setError(getErrorMessage(cause));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void loadMyAuctions(); }, [loadMyAuctions, auctions]);

  async function submitAuction(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!DEMO_SELLER_ID) {
      showToast({ type: "error", title: "Chưa cấu hình tài khoản người bán", description: "Thiết lập VITE_DEMO_SELLER_ID trong môi trường frontend." });
      return;
    }
    setSaving(true);
    try {
      const start = new Date(form.startTime);
      const end = new Date(form.endTime);
      const created = await auctionApi.createAuction({
        ...form,
        startingPrice: Number(form.startingPrice),
        sellerId: DEMO_SELLER_ID,
        startTime: start.toISOString(),
        endTime: end.toISOString()
      });
      showToast({ type: "success", title: "Đã tạo phiên đấu giá", description: created.product.name });
      setForm({ productName: "", productDescription: "", imageUrl: "", startingPrice: "", startTime: "", endTime: "" });
      await Promise.all([refreshAuctions(), loadMyAuctions()]);
    } catch (cause) {
      showToast({ type: "error", title: "Tạo phiên chưa thành công", description: getErrorMessage(cause) });
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="workspace-page">
      <PageIntro eyebrow="KÊNH NGƯỜI BÁN" title={<>Đưa món đồ của bạn<br /><span>lên sàn đấu giá.</span></>} detail="Tạo phiên đấu giá mới và theo dõi các phiên gắn với tài khoản người bán." />
      {!DEMO_SELLER_ID && <div className="inline-alert">API hiện chưa có đăng nhập. Để dùng luồng Development, cấu hình VITE_DEMO_SELLER_ID bằng ID người bán hợp lệ.</div>}
      <div className="seller-layout">
        <section className="form-card">
          <div className="form-card-heading"><span className="form-heading-icon"><Plus size={18} /></span><div><h2>Tạo phiên mới</h2><p>Thông tin sản phẩm và thời gian mở phiên</p></div></div>
          <form className="seller-form" onSubmit={(event) => void submitAuction(event)}>
            <Field label="Tên sản phẩm" required><input value={form.productName} onChange={(event) => setForm({ ...form, productName: event.target.value })} maxLength={200} required placeholder="Ví dụ: Máy ảnh film cổ điển" /></Field>
            <Field label="Mô tả"><textarea value={form.productDescription} onChange={(event) => setForm({ ...form, productDescription: event.target.value })} rows={4} maxLength={10000} placeholder="Mô tả tình trạng, xuất xứ và điểm đặc biệt..." /></Field>
            <Field label="Đường dẫn hình ảnh"><input type="url" value={form.imageUrl} onChange={(event) => setForm({ ...form, imageUrl: event.target.value })} placeholder="https://..." /></Field>
            <Field label="Giá khởi điểm (₫)" required><input type="number" min="1" step="1" value={form.startingPrice} onChange={(event) => setForm({ ...form, startingPrice: event.target.value })} required placeholder="Nhập giá khởi điểm" /></Field>
            <div className="field-grid">
              <Field label="Bắt đầu lúc" required><input type="datetime-local" value={form.startTime} onChange={(event) => setForm({ ...form, startTime: event.target.value })} required /></Field>
              <Field label="Kết thúc lúc" required><input type="datetime-local" value={form.endTime} onChange={(event) => setForm({ ...form, endTime: event.target.value })} required /></Field>
            </div>
            <button className="button button-dark full-button" type="submit" disabled={saving || !DEMO_SELLER_ID}>{saving ? <LoaderCircle className="spin" size={17} /> : <Plus size={17} />}{saving ? "Đang tạo phiên..." : "Tạo phiên đấu giá"}</button>
          </form>
        </section>
        <section className="seller-list-card">
          <div className="form-card-heading"><span className="form-heading-icon form-icon-green"><LayoutDashboard size={18} /></span><div><h2>Phiên của tôi</h2><p>Các phiên lấy từ dữ liệu hệ thống</p></div></div>
          {!DEMO_SELLER_ID ? <EmptyState title="Cần cấu hình tài khoản" detail="Chưa có API xác thực để tải danh sách phiên theo người bán." /> : loading ? <LoadingState message="Đang tải phiên..." /> : error ? <ErrorBanner message={error} action={() => void loadMyAuctions()} /> : myAuctions.length === 0 ? <EmptyState title="Chưa có phiên nào" detail="Tạo phiên đầu tiên bằng biểu mẫu bên cạnh." /> : (
            <div className="seller-auction-list">
              {myAuctions.map((item) => (
                <Link to={`/auctions/${item.id}`} className="seller-auction-row" key={item.id}>
                  <div className="seller-product-mark"><Package size={20} /></div><div className="seller-row-copy"><strong>{item.product.name}</strong><span>{statusLabel(effectiveStatus(item.status, item.endTime))} · Kết thúc {formatDate(item.endTime)}</span></div><div className="seller-row-price"><strong>{formatMoney(item.currentPrice)}</strong><ArrowUpRight size={15} /></div>
                </Link>
              ))}
            </div>
          )}
        </section>
      </div>
    </div>
  );
}

function AdminPage() {
  const { auctions, auctionsLoading, refreshAuctions } = useApp();
  const [bids, setBids] = useState<Bid[]>([]);
  const [loadingBids, setLoadingBids] = useState(false);
  const [error, setError] = useState("");

  const loadHistory = useCallback(async () => {
    setLoadingBids(true);
    try {
      const histories = await Promise.all(auctions.map((auction) => auctionApi.getBids(auction.id)));
      setBids(histories.flat().sort((a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime()));
      setError("");
    } catch (cause) {
      setError(getErrorMessage(cause));
    } finally {
      setLoadingBids(false);
    }
  }, [auctions]);

  useEffect(() => { if (auctions.length > 0) void loadHistory(); }, [auctions, loadHistory]);

  return (
    <div className="workspace-page">
      <PageIntro eyebrow="TRUNG TÂM QUẢN TRỊ" title={<>Toàn cảnh hoạt động<br /><span>trên sàn đấu.</span></>} detail="Dữ liệu phiên đấu giá và lịch sử bid được tải trực tiếp từ Auction API." />
      <div className="admin-notice"><Shield size={18} /><div><strong>Chế độ xem hiện tại</strong><span>Backend chưa có API xác thực/phân quyền hoặc CRUD quản trị. Màn hình này chỉ đọc dữ liệu thật và chưa bảo vệ bằng quyền admin.</span></div></div>
      <div className="admin-stats">
        <AdminStat label="TỔNG PHIÊN" value={auctionsLoading ? "—" : auctions.length} icon={<Gavel size={19} />} />
        <AdminStat label="ĐANG DIỄN RA" value={auctions.filter((item) => effectiveStatus(item.status, item.endTime).toLowerCase() === "active").length} icon={<Activity size={19} />} />
        <AdminStat label="TỔNG LƯỢT TRẢ GIÁ" value={loadingBids ? "—" : bids.length} icon={<ArrowUpRight size={19} />} />
      </div>
      <section className="admin-table-card">
        <div className="section-heading compact-heading"><div><div className="section-kicker">DỮ LIỆU TỪ REST API</div><h2>Phiên đấu giá <span>& lịch sử gần đây</span></h2></div><button className="icon-button" onClick={() => void refreshAuctions()} aria-label="Tải lại"><Activity size={17} /></button></div>
        {error && <ErrorBanner message={error} action={() => void loadHistory()} />}
        {auctionsLoading ? <LoadingState message="Đang tải dữ liệu..." /> : (
          <div className="admin-auction-table">
            <div className="admin-table-head"><span>SẢN PHẨM</span><span>TRẠNG THÁI</span><span>GIÁ HIỆN TẠI</span><span>KẾT THÚC</span><span /></div>
            {auctions.map((auction) => { const state = effectiveStatus(auction.status, auction.endTime); return <Link className="admin-table-row" key={auction.id} to={`/auctions/${auction.id}`}><strong>{auction.productName}</strong><span className={`mini-status ${state.toLowerCase()}`}>{statusLabel(state)}</span><strong>{formatMoney(auction.currentPrice)}</strong><span>{formatDate(auction.endTime)}</span><ArrowUpRight size={15} /></Link>; })}
          </div>
        )}
      </section>
      <section className="admin-capabilities">
        <div><Users size={20} /><strong>Quản lý người dùng</strong><span>Chưa có Users API</span></div>
        <div><Package size={20} /><strong>Quản lý sản phẩm</strong><span>Chưa có Products API</span></div>
        <div><Clock3 size={20} /><strong>Lịch sử trả giá</strong><span>{loadingBids ? "Đang tải..." : `${bids.length} lượt từ API`}</span></div>
      </section>
      {bids.length > 0 && <section className="admin-history"><div className="section-heading compact-heading"><div><div className="section-kicker">LỊCH SỬ GẦN ĐÂY</div><h2>Lượt trả giá mới nhất</h2></div></div><div className="admin-history-list">{bids.slice(0, 8).map((bid) => <div key={bid.id} className="admin-history-row"><span className="bid-avatar avatar-2">{bid.bidderName.slice(0, 1).toUpperCase()}</span><span><strong>{bid.bidderName}</strong><small>{formatDate(bid.createdAt)}</small></span><strong>{formatMoney(bid.amount)}</strong><Link to={`/auctions/${bid.auctionId}`} aria-label="Mở phiên"><ArrowUpRight size={15} /></Link></div>)}</div></section>}
    </div>
  );
}

function AuthPage({ mode }: { mode: "login" | "register" }) {
  const isRegister = mode === "register";
  return (
    <div className="auth-page">
      <div className="auth-visual"><div className="auth-visual-brand"><span className="brand-mark"><Gavel size={19} /></span> đấu giá<span>việt</span></div><div className="auth-visual-content"><div className="eyebrow"><span className="eyebrow-dot" /> CỘNG ĐỒNG SƯU TẦM</div><h1>Nơi những<br />món đồ tìm thấy<br /><span>chủ nhân mới.</span></h1><p>Mỗi phiên đấu giá là một câu chuyện đang chờ được tiếp nối.</p><div className="auth-deco"><div /><div /><Gavel size={58} /></div></div></div>
      <div className="auth-form-wrap">
        <Link className="auth-back" to="/"><ArrowLeft size={16} /> Về trang chủ</Link>
        <div className="auth-form-card">
          <div className="section-kicker">{isRegister ? "BẮT ĐẦU HÀNH TRÌNH" : "CHÀO MỪNG TRỞ LẠI"}</div>
          <h2>{isRegister ? "Tạo tài khoản" : "Đăng nhập"}</h2>
          <p className="auth-intro">{isRegister ? "Tham gia cộng đồng đấu giá và khám phá những món đồ độc đáo." : "Đăng nhập để tiếp tục theo dõi các phiên đấu giá."}</p>
          <div className="backend-unavailable"><Shield size={18} /><span>Backend hiện chưa cung cấp API đăng ký, đăng nhập hoặc xác thực. Biểu mẫu này chưa thể tạo phiên đăng nhập thật.</span></div>
          <form onSubmit={(event) => event.preventDefault()}>
            {isRegister && <Field label="Họ và tên"><input autoComplete="name" required placeholder="Nguyễn Văn An" /></Field>}
            <Field label="Email"><input type="email" autoComplete="email" required placeholder="ban@email.com" /></Field>
            <Field label="Mật khẩu"><input type="password" autoComplete={isRegister ? "new-password" : "current-password"} minLength={8} required placeholder="Ít nhất 8 ký tự" /></Field>
            {isRegister && <Field label="Xác nhận mật khẩu"><input type="password" autoComplete="new-password" minLength={8} required placeholder="Nhập lại mật khẩu" /></Field>}
            <button className="button button-dark full-button" type="submit" disabled><>{isRegister ? <UserPlus size={17} /> : <LogIn size={17} />}{isRegister ? "Tạo tài khoản" : "Đăng nhập"}</></button>
          </form>
          <p className="auth-switch">{isRegister ? "Đã có tài khoản?" : "Bạn chưa có tài khoản?"} <Link to={isRegister ? "/dang-nhap" : "/dang-ky"}>{isRegister ? "Đăng nhập" : "Đăng ký"}</Link></p>
        </div>
        <span className="auth-footer">© 2026 Đấu Giá Việt · Đấu giá minh bạch, kết nối tức thì</span>
      </div>
    </div>
  );
}

function NotFoundPage() {
  return <div className="not-found"><span>404</span><h1>Không tìm thấy trang</h1><p>Đường dẫn có thể đã thay đổi hoặc không tồn tại.</p><Link className="button button-dark" to="/">Về trang chủ <ArrowRight size={16} /></Link></div>;
}

function PageIntro({ eyebrow, title, detail }: { eyebrow: string; title: ReactNode; detail: string }) {
  return <div className="workspace-intro"><div className="eyebrow"><span className="eyebrow-dot" /> {eyebrow}</div><h1>{title}</h1><p>{detail}</p></div>;
}

function Field({ label, required, children }: { label: string; required?: boolean; children: ReactNode }) {
  return <label className="form-field"><span>{label}{required && <i> *</i>}</span>{children}</label>;
}

function AdminStat({ label, value, icon }: { label: string; value: number | string; icon: ReactNode }) {
  return <div className="admin-stat"><span className="admin-stat-icon">{icon}</span><div><span>{label}</span><strong>{value}</strong></div></div>;
}

function LoadingState({ message }: { message: string }) {
  return <div className="loading-state"><LoaderCircle className="spin" size={23} /><span>{message}</span></div>;
}

function EmptyState({ title, detail }: { title: string; detail: string }) {
  return <div className="empty-state"><span><Package size={21} /></span><strong>{title}</strong><p>{detail}</p></div>;
}

function ErrorBanner({ message, action, onBack }: { message: string; action?: () => void; onBack?: () => void }) {
  return <div className="error-banner"><div><WifiOff size={18} /><span>{message}</span></div><div>{onBack && <button onClick={onBack}>Quay lại</button>}{action && <button onClick={action}>Thử lại <ArrowRight size={14} /></button>}</div></div>;
}

function ToastStack({ toasts }: { toasts: ToastMessage[] }) {
  return <div className="toast-stack" aria-live="polite">{toasts.map((toast) => <div className={`toast toast-${toast.type}`} key={toast.id}><span className="toast-icon">{toast.type === "success" ? <Check size={17} /> : toast.type === "error" ? <X size={17} /> : <Wifi size={17} />}</span><span><strong>{toast.title}</strong>{toast.description && <small>{toast.description}</small>}</span></div>)}</div>;
}

export default App;
