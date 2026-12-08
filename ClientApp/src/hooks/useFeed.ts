import { useEffect, useState, useCallback } from 'react';
import type { IPost } from '../types/Post';
import * as postsApi from '../services/api/postsApi';

export default function useFeed(initialLoad = true, pageSize = 10) {
  const [posts, setPosts] = useState<IPost[]>([]);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [nextTimestamp, setNextTimestamp] = useState<string | null>(null);
  const [hasMore, setHasMore] = useState<boolean>(true);

  const load = useCallback(async (refresh = false) => {
    // Prevent loading if already loading, no more data, or error state without refresh
    if (loading) return;
    if (!refresh && !hasMore) return;
    if (!refresh && error && !initialLoad) return;

    setLoading(true);
    try {
      const { posts: fetched, nextTimestamp: next, hasMore: _more } = await postsApi.getFeed(refresh ? null : nextTimestamp, pageSize);
      setPosts((prev) => {
        if (refresh) {
          return fetched;
        }
        // Deduplicate posts by ID to avoid key conflicts
        const combined = [...prev, ...fetched];
        const seen = new Set<string>();
        const deduplicated: typeof combined = [];
        for (const post of combined) {
          if (!seen.has(post.id)) {
            seen.add(post.id);
            deduplicated.push(post);
          }
        }
        return deduplicated;
      });
      setNextTimestamp(next ?? null);
      // If fetched fewer than limit, there's no more data
      setHasMore(fetched.length >= pageSize);
      setError(null);
    } catch (err: any) {
      setError(err?.message ?? 'Lỗi khi tải feed');
      // Stop infinite retry loop on error - don't keep hasMore=true
      setHasMore(false);
    } finally {
      setLoading(false);
    }
  }, [nextTimestamp, pageSize, loading, hasMore, error, initialLoad]);

  useEffect(() => {
    if (!initialLoad) return;
    load(true);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [initialLoad]);

  return {
    posts,
    loading,
    error,
    hasMore,
    load,
    refresh: () => load(true),
  };
}
