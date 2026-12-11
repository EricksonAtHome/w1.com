export interface ArticlePatch {
  title?: string;
  summary?: string;
  isBreakingNews?: boolean;
  isFeatured?: boolean;
}

/**
 * The API's update replaces the whole article, so a small change (a new
 * title, the breaking flag) is merged into the article as it stands first.
 */
export const useArticleSave = () => {
  const client = useArabicDiracoClient();

  const saveArticle = async (id: string, patch: ArticlePatch) => {
    const current: any = await client.getArticleBySlugOrId(id);
    return client.updateArticle(id, {
      title: patch.title ?? current.title,
      summary: patch.summary ?? current.summary ?? '',
      content: current.content ?? '',
      coverImageUrl: current.coverImageUrl ?? null,
      audioVersionUrl: current.audioVersionUrl ?? null,
      publisher: current.publisher ?? null,
      isBreakingNews: patch.isBreakingNews ?? !!current.isBreakingNews,
      isFeatured: patch.isFeatured ?? !!current.isFeatured,
      scheduledPublishAtUtc: current.scheduledPublishAtUtc ?? null,
      categoryIds: (current.categories ?? []).map((c: any) => c.id).filter(Boolean),
      tags: current.tags ?? [],
    });
  };

  return { saveArticle };
};
