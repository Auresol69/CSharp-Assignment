import { useState, useRef, useEffect } from 'react';
import { Image as ImageIcon, Send, X, Smile, BarChart2, MapPin, Loader2 } from 'lucide-react';
import { useTheme } from '../../context/ThemeContext';
import { createPost, getModerationStatus } from '../../services/api/postsApi';
import type { IPostModerationStatusDto } from '../../types/Post';

const CreatePost = ({ onPostCreated }: { onPostCreated: (post: any) => void }) => {
  const { theme } = useTheme();
  const isDark = theme === 'dark';

  const [isExpanded, setIsExpanded] = useState(false);
  const [content, setContent] = useState('');
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [selectedImage, setSelectedImage] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [error, setError] = useState('');
  const [moderationNotice, setModerationNotice] = useState<IPostModerationStatusDto | null>(null);
  const [statusCheckError, setStatusCheckError] = useState('');
  const onPostCreatedRef = useRef(onPostCreated);

  useEffect(() => {
    onPostCreatedRef.current = onPostCreated;
  }, [onPostCreated]);

  useEffect(() => {
    if (!moderationNotice || moderationNotice.status === 'Approved' || moderationNotice.status === 'Rejected') {
      return;
    }

    let cancelled = false;
    let timer: ReturnType<typeof setTimeout>;

    const pollStatus = async () => {
      try {
        const status = await getModerationStatus(moderationNotice.postId);
        if (cancelled) return;

        setModerationNotice(status);
        setStatusCheckError('');
        if (status.status === 'Approved') {
          onPostCreatedRef.current(status);
          return;
        }
      } catch {
        if (!cancelled) {
          setStatusCheckError('Không kiểm tra được trạng thái kiểm duyệt. Hệ thống sẽ thử lại.');
        }
      }

      if (!cancelled) {
        timer = setTimeout(pollStatus, 4000);
      }
    };

    timer = setTimeout(pollStatus, 2500);
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [moderationNotice?.postId, moderationNotice?.status]);

  // Lấy thông tin user từ auth đã lưu
  const getAuthUser = () => {
    try {
      const auth = localStorage.getItem('auth');
      if (auth) return JSON.parse(auth)?.user ?? {};
    } catch {
      // silent
    }
    return {};
  };

  const fileInputRef = useRef<HTMLInputElement>(null);
  const containerRef = useRef<HTMLDivElement>(null);

  const handleImageChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (file) {
      setSelectedFile(file);
      const reader = new FileReader();
      reader.onloadend = () => setSelectedImage(reader.result as string);
      reader.readAsDataURL(file);
      setError('');
    }
  };

  const handleSubmit = async () => {
    if (!content.trim()) return;

    try {
      setIsSubmitting(true);
      setError('');
      setStatusCheckError('');
      setModerationNotice(null);

      const formData = new FormData();
      formData.append('Content', content);
      if (selectedFile) formData.append('MediaFile', selectedFile);

      const response = await createPost(formData);
      setModerationNotice({
        postId: response.idPost,
        status: response.moderationStatus ?? 'Pending',
        category: response.moderationCategory,
        reason: response.moderationReason,
      });
      onPostCreated(response);

      setContent('');
      setSelectedImage(null);
      setSelectedFile(null);
      setIsExpanded(false);
    } catch {
      setError('Không tạo được bài viết. Vui lòng đăng nhập lại hoặc kiểm tra kết nối.');
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleBlur = (e: React.FocusEvent) => {
    if (containerRef.current && !containerRef.current.contains(e.relatedTarget as Node)) {
      if (!content.trim() && !selectedImage) setIsExpanded(false);
    }
  };

  return (
    <div
      ref={containerRef}
      onBlur={handleBlur}
      tabIndex={-1}
      className={`p-3 sm:p-4 rounded-2xl shadow-sm border transition-all duration-300 ease-in-out outline-none
        ${isDark ? 'bg-gray-900' : 'bg-white'}
        ${isExpanded ? (isDark ? 'border-blue-500/50 shadow-lg' : 'border-blue-300 shadow-md') : (isDark ? 'border-gray-800' : 'border-gray-200')}`}
    >
      <div className="flex gap-3 sm:gap-4">
        <img
          src={getAuthUser()?.avatarUrl ?? `https://api.dicebear.com/7.x/avataaars/svg?seed=${getAuthUser()?.id ?? 'me'}`}
          className={`w-8 h-8 sm:w-10 sm:h-10 rounded-full object-cover transition-transform ${isExpanded ? 'scale-105 sm:scale-110' : ''}`}
          alt="avatar"
        />

        <div className="flex-1">
          <textarea
            placeholder="Bạn đang nghĩ gì thế?"
            onFocus={() => setIsExpanded(true)}
            className={`w-full bg-transparent border-none focus:ring-0 outline-none resize-none transition-all duration-300
              ${isDark ? 'text-white placeholder-gray-500' : 'text-gray-900 placeholder-gray-400'}
              ${isExpanded ? 'min-h-25 text-sm sm:text-base' : 'min-h-10 text-xs sm:text-sm flex items-center pt-2'}`}
            value={content}
            onChange={(e) => setContent(e.target.value)}
          />

          {selectedImage && (
            <div className="relative mt-3 group">
              <img src={selectedImage} className="max-h-60 sm:max-h-80 w-full rounded-xl object-cover border border-gray-700" alt="preview" />
              <button onClick={() => { setSelectedImage(null); setSelectedFile(null); setError(''); }} className="absolute top-2 right-2 p-1.5 bg-black/60 rounded-full text-white hover:bg-black/80">
                <X size={16} />
              </button>
              <p className="mt-2 text-xs text-amber-600">
                MVP hiện chỉ kiểm duyệt văn bản; ảnh đính kèm chưa được AI phân tích.
              </p>
            </div>
          )}
        </div>
      </div>

      {error && <p className="mt-3 text-sm font-bold text-red-500">{error}</p>}
      {moderationNotice && (
        <div className={`mt-3 rounded-xl border px-3 py-2 text-sm ${
          moderationNotice.status === 'Rejected'
            ? 'border-red-500/30 bg-red-500/10 text-red-600'
            : moderationNotice.status === 'Approved'
              ? 'border-emerald-500/30 bg-emerald-500/10 text-emerald-600'
              : 'border-amber-500/30 bg-amber-500/10 text-amber-700'
        }`}>
          <strong>
            {moderationNotice.status === 'Approved'
              ? 'Bài viết đã được duyệt.'
              : moderationNotice.status === 'Rejected'
                ? 'Bài viết không được duyệt.'
                : moderationNotice.status === 'NeedsReview'
                  ? 'Bài viết đang chờ admin xem xét.'
                  : 'Bài viết đang được kiểm duyệt.'}
          </strong>
          {moderationNotice.reason && <p className="mt-1">{moderationNotice.reason}</p>}
          {statusCheckError && <p className="mt-1">{statusCheckError}</p>}
        </div>
      )}

      <div className={`overflow-hidden transition-all duration-500 ease-in-out ${isExpanded || selectedImage ? 'max-h-50 opacity-100 mt-3 sm:mt-4' : 'max-h-0 opacity-0'}`}>
        <div className={`pt-3 border-t flex flex-wrap sm:flex-nowrap justify-between items-center gap-2 ${isDark ? 'border-gray-800' : 'border-gray-100'}`}>
          <div className="flex gap-0.5 sm:gap-1">
            <button onClick={() => fileInputRef.current?.click()} className={`p-2 rounded-full transition-colors ${isDark ? 'hover:bg-gray-800 text-green-400' : 'hover:bg-green-50 text-green-600'}`}><ImageIcon size={18} /></button>
            <input type="file" hidden ref={fileInputRef} accept="image/*" onChange={handleImageChange} />
            <button className={`p-2 rounded-full transition-colors ${isDark ? 'hover:bg-gray-800 text-yellow-400' : 'hover:bg-yellow-50 text-yellow-600'}`}><Smile size={18} /></button>
            <button className={`p-2 rounded-full transition-colors ${isDark ? 'hover:bg-gray-800 text-blue-400' : 'hover:bg-blue-50 text-blue-600'}`}><MapPin size={18} /></button>
            <button className={`p-2 rounded-full transition-colors ${isDark ? 'hover:bg-gray-800 text-purple-400' : 'hover:bg-purple-50 text-purple-600'}`}><BarChart2 size={18} /></button>
          </div>

          <button
            onClick={handleSubmit}
            onMouseDown={(e) => e.preventDefault()}
            disabled={!content.trim() || isSubmitting}
            className={`w-full sm:w-auto px-6 py-2 rounded-full text-sm font-bold flex items-center justify-center gap-2 transition-all
              ${(!content.trim() || isSubmitting) ? 'bg-gray-300 text-gray-500 cursor-not-allowed' : 'bg-blue-600 text-white hover:bg-blue-700 active:scale-95'}`}
          >
            {isSubmitting ? <Loader2 size={14} className="animate-spin" /> : <Send size={14} />}
            <span>{isSubmitting ? 'Đang đăng...' : 'Đăng'}</span>
          </button>
        </div>
      </div>
    </div>
  );
};

export default CreatePost;
