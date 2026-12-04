import { useEffect, useMemo, useState } from "react";
import { AlertTriangle, Ban, Check, Loader2, ShieldAlert, Undo2, Users, XCircle } from "lucide-react";
import {
  getPostModerationQueue,
  getReportedPosts,
  getReportsByPost,
  removeFromBlacklist,
  resolvePostModeration,
} from "../../services/api/moderationApi";
import type { IPostModerationQueueItem, IPostReportDetail, IReportedPostSummary } from "../../types/Moderation";
import { useTheme } from "../../context/ThemeContext";

const Moderation = () => {
  const { theme } = useTheme();
  const isDark = theme === "dark";

  const [summaries, setSummaries] = useState<IReportedPostSummary[]>([]);
  const [selectedPostId, setSelectedPostId] = useState<string | null>(null);
  const [reports, setReports] = useState<IPostReportDetail[]>([]);
  const [loadingSummaries, setLoadingSummaries] = useState(true);
  const [loadingReports, setLoadingReports] = useState(false);
  const [actionLoading, setActionLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [moderationQueue, setModerationQueue] = useState<IPostModerationQueueItem[]>([]);
  const [queueLoading, setQueueLoading] = useState(true);
  const [queueError, setQueueError] = useState<string | null>(null);
  const [queueActionPostId, setQueueActionPostId] = useState<string | null>(null);

  useEffect(() => {
    const loadSummaries = async () => {
      try {
        setError(null);
        const data = await getReportedPosts();
        setSummaries(data);
        setSelectedPostId((current) => current ?? data[0]?.postId ?? null);
      } catch {
        setError("Không tải được danh sách bài bị báo cáo. Hãy kiểm tra quyền Admin và token đăng nhập.");
      } finally {
        setLoadingSummaries(false);
      }
    };

    void loadSummaries();
  }, []);

  useEffect(() => {
    const loadQueue = async () => {
      try {
        setQueueError(null);
        setModerationQueue(await getPostModerationQueue());
      } catch {
        setQueueError("Không tải được hàng chờ kiểm duyệt AI.");
      } finally {
        setQueueLoading(false);
      }
    };

    void loadQueue();
  }, []);

  useEffect(() => {
    if (!selectedPostId) {
      setReports([]);
      return;
    }

    const loadReports = async () => {
      try {
        setLoadingReports(true);
        setError(null);
        const data = await getReportsByPost(selectedPostId);
        setReports(data);
      } catch {
        setError("Không tải được chi tiết báo cáo của bài viết này.");
      } finally {
        setLoadingReports(false);
      }
    };

    void loadReports();
  }, [selectedPostId]);

  const selectedSummary = useMemo(
    () => summaries.find((item) => item.postId === selectedPostId) ?? null,
    [summaries, selectedPostId],
  );

  const totalReports = summaries.reduce((sum, item) => sum + item.reportCount, 0);
  const blacklistedCount = summaries.filter((item) => item.isBlacklisted).length;

  const handleUnblacklist = async (postId: string) => {
    try {
      setActionLoading(true);
      setError(null);
      await removeFromBlacklist(postId);
      setSummaries((current) => current.map((item) => item.postId === postId ? { ...item, isBlacklisted: false } : item));
    } catch {
      setError("Không thể gỡ blacklist lúc này.");
    } finally {
      setActionLoading(false);
    }
  };

  const handleModerationDecision = async (postId: string, decision: "Approved" | "Rejected") => {
    try {
      setQueueActionPostId(postId);
      setQueueError(null);
      await resolvePostModeration(postId, decision);
      setModerationQueue((current) => current.filter((item) => item.postId !== postId));
    } catch {
      setQueueError("Không thể cập nhật quyết định kiểm duyệt.");
    } finally {
      setQueueActionPostId(null);
    }
  };

  return (
    <div className={`min-h-screen rounded-3xl border overflow-hidden shadow-2xl ${isDark ? "bg-gray-950 border-gray-800" : "bg-white border-slate-200"}`}>
      <div className={`px-6 py-6 border-b ${isDark ? "bg-gray-900/80 border-gray-800" : "bg-slate-50 border-slate-200"}`}>
        <div className="flex items-start justify-between gap-4 flex-wrap">
          <div>
            <div className="inline-flex items-center gap-2 text-xs uppercase tracking-[0.28em] font-semibold text-orange-500 mb-3">
              <ShieldAlert className="w-4 h-4" /> Moderation
            </div>
            <h1 className="text-3xl font-black tracking-tight">Báo cáo nội dung theo bài đăng</h1>
            <p className={`mt-2 text-sm max-w-2xl ${isDark ? "text-gray-400" : "text-slate-600"}`}>
              Theo dõi các bài viết bị người dùng báo cáo, xem danh sách lý do và gỡ blacklist thủ công khi cần.
            </p>
          </div>

          <div className="grid grid-cols-2 gap-3 w-full sm:w-auto">
            <div className={`rounded-2xl px-4 py-3 border ${isDark ? "bg-gray-900 border-gray-800" : "bg-white border-slate-200"}`}>
              <div className="text-xs uppercase tracking-[0.2em] opacity-60">Reports</div>
              <div className="mt-1 text-2xl font-black">{totalReports}</div>
            </div>
            <div className={`rounded-2xl px-4 py-3 border ${isDark ? "bg-gray-900 border-gray-800" : "bg-white border-slate-200"}`}>
              <div className="text-xs uppercase tracking-[0.2em] opacity-60">Blacklisted</div>
              <div className="mt-1 text-2xl font-black">{blacklistedCount}</div>
            </div>
          </div>
        </div>
      </div>

      <section className={`px-6 py-5 border-b ${isDark ? "border-gray-800 bg-gray-950" : "border-slate-200 bg-white"}`}>
        <div className="flex items-center justify-between gap-3 flex-wrap">
          <div>
            <h2 className="text-xl font-bold">Hàng chờ kiểm duyệt AI</h2>
            <p className={`mt-1 text-sm ${isDark ? "text-gray-400" : "text-slate-600"}`}>
              Bài cần admin xem xét trước khi xuất hiện công khai.
            </p>
          </div>
          <span className="rounded-full bg-amber-500/10 px-3 py-1 text-sm font-semibold text-amber-600">
            {moderationQueue.length} bài
          </span>
        </div>

        {queueError && <p className="mt-3 text-sm text-red-500">{queueError}</p>}
        {queueLoading ? (
          <div className="flex items-center gap-2 py-6 text-sm opacity-70">
            <Loader2 className="h-4 w-4 animate-spin" /> Đang tải hàng chờ...
          </div>
        ) : moderationQueue.length === 0 ? (
          <p className="py-6 text-center text-sm opacity-70">Không có bài viết nào cần admin xem xét.</p>
        ) : (
          <div className="mt-4 grid gap-3">
            {moderationQueue.map((item) => (
              <article
                key={item.postId}
                className={`rounded-2xl border p-4 ${isDark ? "border-gray-800 bg-gray-900" : "border-slate-200 bg-slate-50"}`}
              >
                <div className="flex items-start justify-between gap-4">
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <strong>{item.authorName ?? "Unknown author"}</strong>
                      <span className="rounded-full bg-amber-500/10 px-2 py-0.5 text-xs font-semibold text-amber-600">
                        {item.status}
                      </span>
                      {item.category && (
                        <span className="text-xs opacity-70">Nhóm: {item.category}</span>
                      )}
                    </div>
                    <p className="mt-2 whitespace-pre-wrap break-words text-sm">{item.content || "Không có văn bản"}</p>
                    {item.reason && <p className="mt-2 text-sm text-amber-600">{item.reason}</p>}
                    <p className="mt-2 text-xs opacity-50">
                      {new Date(item.createdAt).toLocaleString()} · Lần thử: {item.moderationAttempts}
                    </p>
                  </div>
                  <div className="flex shrink-0 gap-2">
                    <button
                      type="button"
                      disabled={queueActionPostId === item.postId}
                      onClick={() => void handleModerationDecision(item.postId, "Approved")}
                      className="inline-flex items-center gap-1 rounded-xl bg-emerald-600 px-3 py-2 text-xs font-semibold text-white disabled:opacity-50"
                    >
                      <Check className="h-4 w-4" /> Duyệt
                    </button>
                    <button
                      type="button"
                      disabled={queueActionPostId === item.postId}
                      onClick={() => void handleModerationDecision(item.postId, "Rejected")}
                      className="inline-flex items-center gap-1 rounded-xl bg-red-600 px-3 py-2 text-xs font-semibold text-white disabled:opacity-50"
                    >
                      {queueActionPostId === item.postId
                        ? <Loader2 className="h-4 w-4 animate-spin" />
                        : <XCircle className="h-4 w-4" />}
                      Từ chối
                    </button>
                  </div>
                </div>
              </article>
            ))}
          </div>
        )}
      </section>

      <div className="grid xl:grid-cols-[360px_1fr] gap-0 min-h-[calc(100vh-11rem)]">
        <aside className={`border-r ${isDark ? "border-gray-800 bg-gray-950" : "border-slate-200 bg-slate-50"}`}>
          <div className="p-4 border-b border-inherit">
            <div className="flex items-center gap-2 text-sm font-semibold">
              <Users className="w-4 h-4" /> Danh sách bài bị báo cáo
            </div>
          </div>

          <div className="p-3 space-y-3 max-h-[calc(100vh-15rem)] overflow-y-auto">
            {loadingSummaries ? (
              <div className="flex items-center justify-center py-12 text-sm opacity-70 gap-2">
                <Loader2 className="w-4 h-4 animate-spin" /> Đang tải...
              </div>
            ) : summaries.length === 0 ? (
              <div className="py-12 text-center text-sm opacity-70">
                Chưa có bài viết nào được báo cáo.
              </div>
            ) : summaries.map((item) => (
              <button
                key={item.postId}
                type="button"
                onClick={() => setSelectedPostId(item.postId)}
                className={`w-full text-left rounded-2xl border p-4 transition-all ${selectedPostId === item.postId
                  ? "border-orange-500 bg-orange-500/10 shadow-lg shadow-orange-500/10"
                  : isDark
                    ? "border-gray-800 bg-gray-900 hover:bg-gray-900/80"
                    : "border-slate-200 bg-white hover:bg-slate-50"}`}
              >
                <div className="flex items-start gap-3">
                  <div className={`w-11 h-11 rounded-2xl shrink-0 flex items-center justify-center font-black ${item.isBlacklisted ? "bg-red-500/15 text-red-500" : "bg-orange-500/15 text-orange-500"}`}>
                    {item.reportCount}
                  </div>
                  <div className="min-w-0 flex-1">
                    <div className="flex items-center gap-2 flex-wrap">
                      <span className="font-bold truncate">{item.authorName ?? "Unknown author"}</span>
                      {item.isBlacklisted && (
                        <span className="inline-flex items-center gap-1 text-[11px] font-semibold px-2 py-1 rounded-full bg-red-500/15 text-red-500">
                          <Ban className="w-3 h-3" /> Blacklisted
                        </span>
                      )}
                    </div>
                    <p className={`mt-1 text-sm line-clamp-3 ${isDark ? "text-gray-400" : "text-slate-600"}`}>
                      {item.content || "Không có nội dung"}
                    </p>
                    <div className="mt-3 text-xs uppercase tracking-[0.18em] opacity-60">Post ID: {item.postId}</div>
                  </div>
                </div>
              </button>
            ))}
          </div>
        </aside>

        <section className="p-4 sm:p-6">
          {error && (
            <div className="mb-4 rounded-2xl border border-red-500/30 bg-red-500/10 px-4 py-3 text-sm text-red-600">
              {error}
            </div>
          )}

          {!selectedSummary ? (
            <div className={`rounded-3xl border p-8 text-center ${isDark ? "border-gray-800 bg-gray-900" : "border-slate-200 bg-white"}`}>
              Chọn một bài viết bên trái để xem danh sách báo cáo.
            </div>
          ) : (
            <div className="space-y-4">
              <div className={`rounded-3xl border p-5 ${isDark ? "border-gray-800 bg-gray-900" : "border-slate-200 bg-white"}`}>
                <div className="flex items-start justify-between gap-4 flex-wrap">
                  <div>
                    <div className="text-xs uppercase tracking-[0.2em] opacity-60">Selected post</div>
                    <h2 className="mt-2 text-2xl font-black">{selectedSummary.authorName ?? "Unknown author"}</h2>
                    <p className={`mt-2 ${isDark ? "text-gray-400" : "text-slate-600"}`}>{selectedSummary.content || "Không có nội dung"}</p>
                  </div>

                  <div className="flex flex-col items-end gap-3">
                    <div className="text-right">
                      <div className="text-xs uppercase tracking-[0.2em] opacity-60">Reports</div>
                      <div className="text-3xl font-black">{selectedSummary.reportCount}</div>
                    </div>
                    {selectedSummary.isBlacklisted ? (
                      <button
                        type="button"
                        disabled={actionLoading}
                        onClick={() => handleUnblacklist(selectedSummary.postId)}
                        className="inline-flex items-center gap-2 rounded-2xl px-4 py-2 text-sm font-semibold bg-emerald-500 text-white hover:bg-emerald-400 disabled:opacity-60"
                      >
                        {actionLoading ? <Loader2 className="w-4 h-4 animate-spin" /> : <Undo2 className="w-4 h-4" />}
                        Gỡ blacklist
                      </button>
                    ) : (
                      <div className="inline-flex items-center gap-2 rounded-2xl px-4 py-2 text-sm font-semibold bg-orange-500/10 text-orange-600">
                        <AlertTriangle className="w-4 h-4" /> Chưa blacklist
                      </div>
                    )}
                  </div>
                </div>
              </div>

              <div className={`rounded-3xl border p-5 ${isDark ? "border-gray-800 bg-gray-900" : "border-slate-200 bg-white"}`}>
                <div className="flex items-center justify-between gap-3 mb-4">
                  <h3 className="text-lg font-bold">Danh sách báo cáo</h3>
                  {loadingReports && <Loader2 className="w-4 h-4 animate-spin opacity-60" />}
                </div>

                <div className="space-y-3">
                  {reports.length === 0 ? (
                    <div className="py-8 text-center text-sm opacity-70">Chưa có báo cáo cho bài viết này.</div>
                  ) : reports.map((report) => (
                    <div key={report.reportId} className={`rounded-2xl border p-4 ${isDark ? "border-gray-800 bg-gray-950" : "border-slate-200 bg-slate-50"}`}>
                      <div className="flex items-start gap-3">
                        <div className="w-10 h-10 rounded-full overflow-hidden bg-slate-200 shrink-0">
                          {report.reporterAvatarUrl ? (
                            <img src={report.reporterAvatarUrl} alt={report.reporterName ?? "Reporter"} className="w-full h-full object-cover" />
                          ) : null}
                        </div>
                        <div className="min-w-0 flex-1">
                          <div className="flex items-center justify-between gap-3 flex-wrap">
                            <div className="font-semibold">{report.reporterName ?? "Unknown reporter"}</div>
                            <div className="text-xs uppercase tracking-[0.18em] opacity-50">{report.reportId}</div>
                          </div>
                          <p className={`mt-2 text-sm ${isDark ? "text-gray-300" : "text-slate-700"}`}>
                            {report.reason || "Không có lý do cụ thể"}
                          </p>
                        </div>
                      </div>
                    </div>
                  ))}
                </div>
              </div>
            </div>
          )}
        </section>
      </div>
    </div>
  );
};

export default Moderation;
