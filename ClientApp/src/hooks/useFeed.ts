import { useEffect, useState, useCallback } from 'react';
import type { IPost } from '../types/Post';
import * as postsApi from '../services/api/postsApi';

export type FeedMode = 'latest' | 'recommended';

export default function useFeed(
  initialLoad = true,
  pageSize = 10,
  mode: FeedMode = 'latest',
  filterTag: string | null = null
) {
  const [posts, setPosts] = useState<IPost[]>([]);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [nextTimestamp, setNextTimestamp] = useState<string | null>(null);
  const [page, setPage] = useState<number>(1);
  const [hasMore, setHasMore] = useState<boolean>(true);

  const load = useCallback(async (refresh = false) => {
    if (loading) return;
    if (!refresh && !hasMore) return;
    if (!refresh && error && !initialLoad) return;

    setLoading(true);
    try {
      const targetPage = refresh ? 1 : page;
      let fetched: IPost[] = [];
      let next: string | null = null;
      let more = false;

      if (filterTag) {
        const res = await postsApi.getPostsByHashtag(filterTag, targetPage, pageSize);
        fetched = res.posts;
        more = res.hasMore && fetched.length >= pageSize;
        setPage(targetPage + 1);
      } else if (mode === 'recommended') {
        const res = await postsApi.getRecommendedPosts(targetPage, pageSize);
        fetched = res.posts;
        more = res.hasMore && fetched.length >= pageSize;
        setPage(targetPage + 1);
      } else {
        const res = await postsApi.getFeed(refresh ? null : nextTimestamp, pageSize);
        fetched = res.posts;
        next = res.nextTimestamp ?? null;
        more = fetched.length >= pageSize;
      }

      setPosts((prev) => {
        if (refresh) {
          return fetched;
        }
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
      setNextTimestamp(next);
      setHasMore(more);
      setError(null);
    } catch (err: any) {
      setError(err?.message ?? 'Lỗi khi tải feed');
      setHasMore(false);
    } finally {
      setLoading(false);
    }
  }, [nextTimestamp, page, pageSize, mode, filterTag, loading, hasMore, error, initialLoad]);

  useEffect(() => {
    if (!initialLoad) return;
    setPosts([]);
    setNextTimestamp(null);
    setPage(1);
    setHasMore(true);
    setError(null);
    load(true);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [initialLoad, mode, filterTag]);

  return {
    posts,
    loading,
    error,
    hasMore,
    load,
    refresh: () => load(true),
  };
}
