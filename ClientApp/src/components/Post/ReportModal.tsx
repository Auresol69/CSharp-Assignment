import React, { useState } from 'react';
import { reportPost } from '../../services/api/postsApi';

interface ReportModalProps {
  postId: string;
  onClose: () => void;
}

const ReportModal: React.FC<ReportModalProps> = ({ postId, onClose }) => {
  const [reason, setReason] = useState('Spam');
  const [description, setDescription] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState(false);

  const handleSubmit = async () => {
    setLoading(true);
    setError(null);
    try {
      const fullReason = `${reason}: ${description}`.trim();
      await reportPost(postId, fullReason);
      setSuccess(true);
      setTimeout(onClose, 1500);
    } catch (err: any) {
      setError(err?.response?.data?.message || 'Gửi báo cáo thất bại');
    } finally {
      setLoading(false);
    }
  };

  if (success) return <div className="fixed inset-0 flex items-center justify-center bg-black/50 z-50 p-4"><div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg">✅ Đã gửi báo cáo thành công!</div></div>;

  return (
    <div className="fixed inset-0 flex items-center justify-center bg-black/50 z-50 p-4">
      <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg w-full max-w-md">
        <h2 className="text-xl font-bold mb-4 dark:text-white">Báo cáo bài viết</h2>
        <select value={reason} onChange={(e) => setReason(e.target.value)} className="w-full p-2 mb-4 rounded border dark:bg-gray-700 dark:text-white">
          <option>Spam</option>
          <option>Nội dung nhạy cảm</option>
          <option>Ngôn từ thù ghét</option>
          <option>Thông tin sai lệch</option>
          <option>Khác</option>
        </select>
        <textarea placeholder="Mô tả chi tiết (tùy chọn)" value={description} onChange={(e) => setDescription(e.target.value)} className="w-full p-2 mb-4 rounded border dark:bg-gray-700 dark:text-white" />
        {error && <p className="text-red-500 text-sm mb-4">{error}</p>}
        <div className="flex justify-end gap-2">
          <button onClick={onClose} className="px-4 py-2 rounded bg-gray-200 dark:bg-gray-600 dark:text-white">Hủy</button>
          <button onClick={handleSubmit} disabled={loading} className="px-4 py-2 rounded bg-red-600 text-white font-bold">{loading ? 'Đang gửi...' : 'Gửi báo cáo'}</button>
        </div>
      </div>
    </div>
  );
};

export default ReportModal;