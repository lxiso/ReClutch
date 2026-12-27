import Card from '../components/Card';
import ScreenshotCard from '../components/ScreenshotCard';
import React, {MutableRefObject, useEffect, useMemo, useRef, useState} from 'react';
import {Virtuoso} from 'react-virtuoso';
import {postMessage} from '../helpers/messenger';
import {requestVideos} from '../helpers/retrieveVideos';
import GameSidebar, {GameEntry} from '../components/GameSidebar';
import DiskUsage from '../components/DiskUsage';
import {CARD_GAP, buildRows, columnsFor, daysAgo, isByDay} from '../helpers/libraryRows';
import {formatBytes} from '../helpers/utils';
import SelectionBar from '../components/SelectionBar';
import {fetchAndUpdateLatestLeagueVersionIfNeeded} from '../integrations/league';
import {useTranslation} from 'react-i18next';
import {idsOf, pathsOf, useLibraryMutations} from '../helpers/libraryMutate';
import LibraryToolbar from '../components/LibraryToolbar';
import {LowDiskNotice, PreviewList} from '../components/StoragePanel';
import {useLibraryStorage} from '../helpers/libraryStorage';
import {useAutoImportNews} from '../helpers/libraryAutoImport';
import type {ProbeStatus} from '../helpers/libraryProbe';
import TimelineRail from '../components/TimelineRail';
import ImportDialog from '../components/ImportDialog';
import {LocateDialog, RelinkNotice} from '../components/RelinkPanel';
import {RemuxPanel} from '../components/RemuxPanel';
import {useLibraryRemux} from '../helpers/libraryRemux';
import {useLibraryRelink} from '../helpers/libraryRelink';
import {useCapabilities} from '../helpers/capabilities';
import {MontageClip, makeClip} from '../helpers/montage';
import {createProject} from '../helpers/montageSession';
import {montageErrorKey} from './Editor';
import {
  isFiltering,
  itemToVideo,
  pruneSelection,
  rangeKeys,
  toggleKey,
  useLibraryQuery,
  selectionKey,
  withUnavailable,
  isScreenshot,
  videoTab,
  PAGE_SIZE,
  LibraryFilters,
} from '../helpers/library';

interface Props {
  videoType: string;
  gameList: string[];
  game: string;
  sortBy: string;
  videos: Video[];
  size: number;
  // where the list was left, kept by the application while another page is open
  scroll: MutableRefObject<number>;
  // what the library is still making behind the list (probes, pictures)
  probe?: ProbeStatus;
  // the last revision of the library the application heard of: the library is asked again when it changes
  revision?: number;
  // shows a toast of the application (the videos the watched folders brought in while this page is open)
  notify?: (toast: ModalData) => void;
  // the oldest recordings are cleaned up when the disk fills (a setting of the user)
  cleanup?: boolean;
}

export const AUTO_IMPORT_TOAST_ID = 'LibraryAutoImport';

const TITLES: Record<string, string> = {
  Sessions: 'menuItem01',
  Clips: 'menuItem02',
  Screenshots: 'menuItemScreenshots',
};

// a picture for each game, from the newest video seen of it: kept while the application is open, because the list of one game does
// not have the others
export const gamePictures = new Map<string, string>();

function pictureOf(video: Video): string | undefined {
  if (video.thumbUrl) return video.thumbUrl;
  return video.thumbnail ? `${video.folder}/${encodeURIComponent(video.game)}/.thumbs/${video.thumbnail}` : undefined;
}

interface CardActions {
  select: (e: React.ChangeEvent<HTMLInputElement>, video: Video) => void;
  removeReference: (video: Video) => void;
  locate: (id: string) => void;
}

// one item of the list. While the list scrolls all the rows in view are asked for again at every step: the cards that did not
// change are not drawn again
const LibraryCard: React.FC<{
  video: Video;
  tab: string;
  byDay: boolean;
  checked: boolean;
  canLocate: boolean;
  locating: boolean;
  actions: CardActions;
}> = React.memo(({video, tab, byDay, checked, canLocate, locating, actions}) =>
  isScreenshot(video, tab) ? (
    <ScreenshotCard
      byDay={byDay}
      game={video.game}
      fileName={video.fileName}
      folder={video.folder}
      thumb={video.thumbnail}
      date={video.date}
      size={video.size}
      width={video.metadata.screenshot?.width}
      height={video.metadata.screenshot?.height}
      checked={checked}
      state={video.state}
      external={video.external}
      mediaUrl={video.mediaUrl}
      thumbUrl={video.thumbUrl}
      onRemoveReference={() => actions.removeReference(video)}
      onChange={(e) => actions.select(e, video)}
    />
  ) : (
    <Card
      byDay={byDay}
      game={video.game}
      video={video.fileName}
      videoType={videoTab(video, tab)}
      folder={video.folder}
      date={video.date}
      size={video.size}
      duration={video.metadata.duration}
      kills={video.metadata.kills}
      assists={video.metadata.assists}
      deaths={video.metadata.deaths}
      champion={video.metadata.champion}
      win={video.metadata.win}
      thumb={video.thumbnail}
      id={video.id}
      external={video.external}
      imported={video.imported}
      mediaUrl={video.mediaUrl}
      thumbUrl={video.thumbUrl}
      state={video.state}
      onRemoveReference={() => actions.removeReference(video)}
      onLocate={canLocate && video.id ? () => actions.locate(video.id!) : undefined}
      locating={locating}
      bookmarks={video.metadata.bookmarks}
      autoClip={video.metadata.autoClip}
      clipInfo={video.metadata.clip}
      checked={checked}
      favorite={video.favorite}
      onChange={(e) => actions.select(e, video)}
    />
  ),
);

export const VideosPage: React.FC<Props> = React.memo(({
  videoType,
  gameList,
  game,
  sortBy,
  videos: legacyVideos,
  size,
  scroll,
  probe,
  revision = 0,
  notify,
  cleanup = false,
}) => {
  const {t, i18n} = useTranslation();
  // what is selected is a set of keys (game/file), not a position in a list: the list changes under the user (a new
  // clip, a search) and a position then points at another video
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const anchor = useRef<string | null>(null);
  const [customScrollParent, setCustomScrollParent] = useState<HTMLElement | null>(null);
  const [columns, setColumns] = useState(1);

  const mutations = useLibraryMutations();
  const storage = useLibraryStorage();
  const [text, setText] = useState('');
  const [favoritesOnly, setFavoritesOnly] = useState(false);
  const [month, setMonth] = useState<LibraryFilters['month']>(null);
  const [missingOnly, setMissingOnly] = useState(false);
  const [importing, setImporting] = useState(false);
  // "Locate..." for a missing reference: the dialog of the host where there is one, else a field for the path
  const libraryCaps = useCapabilities('global')?.library;
  const relink = useLibraryRelink(libraryCaps?.picker === true);
  const canLocate = libraryCaps?.relink === true;
  // emptying the trash or running the cleanup changes the space the warning is about
  useEffect(() => {
    if (mutations.result || storage.lastRun) storage.refresh();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [mutations.result, storage.lastRun]);
  // what the watched folders bring in by themselves while this page is open is told once, as a toast of the application
  useAutoImportNews((total) => {
    const parts = [];
    if (total.imported > 0) parts.push(t('rootsArrivedImported', {count: total.imported}));
    if (total.relinked > 0) parts.push(t('rootsArrivedRelinked', {count: total.relinked}));
    // the same id: a new total replaces the toast instead of stacking another
    notify?.({id: AUTO_IMPORT_TOAST_ID, title: parts.join(' '), progress: 0, progressMax: 0});
  }, notify !== undefined);
  const filters: LibraryFilters = {tab: videoType, game, sortBy, text, favoritesOnly, month, missingOnly};
  const filtering = isFiltering(filters);
  // the lists the application pushes are shown as they come; once the user filters, the library is asked and its answer
  // is shown. The query also runs when not filtering, for the timeline
  // the lists and the library are asked again when the application pushes new lists or hears that the library changed
  const refresh = useMemo(() => ({legacyVideos, revision}), [legacyVideos, revision]);
  const library = useLibraryQuery(filters, refresh, filtering ? undefined : 1);
  // the pushed lists hold only what is there. What the library knows is not (its folder is offline, it cannot be read) is asked
  // apart, and shown with them, with its badge. The missing are not: they have a view of their own
  const askUnavailable = !filtering && videoType !== 'Screenshots';
  const unavailable = useLibraryQuery(filters, refresh, PAGE_SIZE, {states: ['offline', 'unreadable'], idPrefix: 'u', enabled: askUnavailable});
  // how many are missing, for the toggle: counted whatever the user searches, and not while the view of them is the page
  const missingCount = useLibraryQuery({...filters, text: '', favoritesOnly: false, month: null, missingOnly: false}, refresh, 1, {
    states: ['missing'],
    allKinds: true,
    idPrefix: 'x',
    enabled: !missingOnly,
  });
  // read by the sidebar in the same drawing the list came in
  useMemo(() => {
    const newest = new Map<string, Video>();
    (legacyVideos ?? []).forEach((v) => {
      const other = newest.get(v.game);
      if (pictureOf(v) && (!other || new Date(v.date) > new Date(other.date))) newest.set(v.game, v);
    });
    newest.forEach((v, name) => gamePictures.set(name, pictureOf(v)!));
  }, [legacyVideos]);

  // how many of this tab each game has, whatever is being looked at now
  const perGame = useLibraryQuery({tab: videoType, game: 'All Games', sortBy: 'Latest', text: '', favoritesOnly: false, month: null}, refresh, 1, {idPrefix: 'g'});
  const games: GameEntry[] = useMemo(() => {
    const counts = perGame.facets?.games;
    const names = new Set([...gameList, ...Object.keys(counts ?? {})]);
    if (game !== 'All Games') names.add(game);
    return [...names]
      .map((name) => ({name, count: counts ? (counts[name] ?? 0) : null, picture: gamePictures.get(name)}))
      .filter((entry) => entry.count !== 0 || entry.name === game)
      .sort((a, b) => (b.count ?? 0) - (a.count ?? 0) || a.name.localeCompare(b.name));
    // the pictures come with the lists
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [perGame.facets, gameList, game, legacyVideos]);
  const unavailableVideos = useMemo(() => (askUnavailable ? unavailable.items.map(itemToVideo) : []), [askUnavailable, unavailable.items]);
  const videos: Video[] | null = useMemo(
    () =>
      filtering
        ? library.loading && library.items.length === 0
          ? null
          : library.items.map(itemToVideo)
        : legacyVideos == null
          ? legacyVideos
          : withUnavailable(legacyVideos, unavailableVideos, sortBy, unavailable.items.length >= unavailable.total),
    [filtering, library.loading, library.items, legacyVideos, unavailableVideos, sortBy, unavailable.items.length, unavailable.total],
  );

  const byDay = isByDay(sortBy);
  const rows = useMemo(() => buildRows(videos ?? [], columns, byDay), [videos, columns, byDay]);
  // making a formatter costs far more than using it, and there is a name for each day in view at every step of the scroll
  const dayFormats = useMemo(
    () => ({
      thisYear: new Intl.DateTimeFormat(i18n.language, {day: 'numeric', month: 'long'}),
      other: new Intl.DateTimeFormat(i18n.language, {day: 'numeric', month: 'long', year: 'numeric'}),
    }),
    [i18n.language],
  );
  const dayName = (date: Date) => {
    const now = new Date();
    const name = (date.getFullYear() === now.getFullYear() ? dayFormats.thisYear : dayFormats.other).format(date);
    const ago = daysAgo(date, now);
    return ago === 0 ? t('libraryToday', {date: name}) : ago === 1 ? t('libraryYesterday', {date: name}) : name;
  };
  useEffect(() => {
    if (!customScrollParent || typeof ResizeObserver === 'undefined') return;
    const measure = () => {
      const style = getComputedStyle(customScrollParent);
      setColumns(columnsFor(customScrollParent.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight)));
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(customScrollParent);
    return () => observer.disconnect();
  }, [customScrollParent]);

  // what is missing is offered the file that looks like its remux (the host looks; the user decides). Only in the view of what is
  // missing, and only for what is kept by reference
  const missingRefs = useMemo(() => (missingOnly && videos ? videos.filter((v) => v.state === 'missing' && v.external && v.id) : []), [missingOnly, videos]);
  const missingIds = useMemo(() => missingRefs.map((v) => v.id!), [missingRefs]);
  const missingNames = useMemo(() => Object.fromEntries(missingRefs.map((v) => [v.id!, v.fileName])), [missingRefs]);
  const remux = useLibraryRemux(missingIds, revision, missingOnly && libraryCaps?.remux === true);
  // The old browser drafts (videoMetadata, by file name) are not purged from here: the list this page holds is one game, one
  // page or one filter of the library, so an entry missing from it is not an entry of a video that is gone. They are cleared by
  // the draft store, one by one, once the host has taken them over or already holds a draft (helpers/libraryDraft.ts)

  // back to where the user was. The list knows the height of a row only after drawing it, so the end moves away on the way there:
  // it is tried again until it arrives
  useEffect(() => {
    const target = scroll.current;
    if (!customScrollParent || target <= 0) return;
    let tries = 0;
    const timer = setInterval(() => {
      customScrollParent.scrollTop = target;
      if (Math.abs(customScrollParent.scrollTop - target) < 2 || ++tries >= 15) clearInterval(timer);
    }, 40);
    // the user scrolls: they are not taken back
    const stop = () => clearInterval(timer);
    customScrollParent.addEventListener('wheel', stop, {passive: true});
    customScrollParent.addEventListener('pointerdown', stop);
    return () => {
      stop();
      customScrollParent.removeEventListener('wheel', stop);
      customScrollParent.removeEventListener('pointerdown', stop);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [customScrollParent]);

  useEffect(() => {
    const hasLeagueOfLegends = legacyVideos?.some((video) => video.game === 'League of Legends');
    if (hasLeagueOfLegends) {
      fetchAndUpdateLatestLeagueVersionIfNeeded();
    }
  }, [legacyVideos]);

  // whatever is no longer in the list is no longer selected
  useEffect(() => {
    if (videos != null) setSelected((current) => (current.size === 0 ? current : pruneSelection(current, videos.map(selectionKey))));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [videos]);

  function onVideoSelected(e: React.ChangeEvent<HTMLInputElement>, video: Video) {
    const key = selectionKey(video);
    const on = (e.target as HTMLInputElement).checked;
    const shift = (e.nativeEvent as MouseEvent).shiftKey === true;
    if (shift && on && videos != null) {
      // shift-click selects everything from the last one chosen
      const range = rangeKeys(videos.map(selectionKey), anchor.current, key);
      setSelected((current) => {
        const next = new Set(current);
        range.forEach((k) => next.add(k));
        return next;
      });
    } else {
      setSelected((current) => toggleKey(current, key, on));
    }
    anchor.current = key;
  }

  // what stays where the user keeps it (a reference) is never deleted from here: it is taken out of the library, by its id,
  // and the file is not touched. The two are asked for apart, each with its own answer
  const chosen = useMemo(() => (selected.size === 0 ? [] : (videos ?? []).filter((v) => selected.has(selectionKey(v)))), [videos, selected]);
  const selectedReferences = chosen.filter((v) => v.external);
  // what is not there now cannot be sent to the trash either (there is nothing to move): it stays selected, for what can be done
  // with it (a favorite, a tag, taking a reference out of the library)
  const deletable = chosen.filter((v) => !v.external && !v.state);
  // the selected videos that can be in a montage, in the order they are shown
  const montageClips = chosen
    .filter((v) => v.id && !v.state && !isScreenshot(v, videoType))
    .map((v) => makeClip(v.id!, v.metadata?.duration ?? 0))
    .filter((c): c is MontageClip => c !== null);
  const createMontage = () =>
    createProject(t('editorNewName', {date: new Date().toLocaleDateString()}), montageClips, (id, code) => {
      if (id) window.location.hash = `/editor/${id}`;
      else notify?.({id: 'EditorCreate', title: t(montageErrorKey(code)), progress: 0, progressMax: 0});
    });

  function onVideoDelete() {
    // by identity where the library knows the media (it goes to the trash, in the recordings folder), by name only for what
    // has no id yet
    const ids = idsOf(selected, deletable).ids;
    const filePaths = pathsOf(selected, deletable);
    const kept = new Set(chosen.filter((v) => v.external || v.state).map(selectionKey));
    setSelected((current) => new Set([...current].filter((key) => kept.has(key))));
    if (ids.length > 0) mutations.mutate('trash', ids);
    if (filePaths.length > 0) postMessage('Delete', {filePaths});
  }

  function removeReferences(ids: string[]) {
    if (ids.length === 0) return;
    const references = new Set(selectedReferences.map(selectionKey));
    setSelected((current) => new Set([...current].filter((key) => !references.has(key))));
    mutations.mutate('removeFromLibrary', ids);
  }

  function clearFilters() {
    setText('');
    setFavoritesOnly(false);
    setMonth(null);
    setMissingOnly(false);
  }

  // what the cards ask for goes through here, always to the latest functions of the page: a card gets the same object every time, so
  // it is drawn again only when its own video changes
  const latest = useRef({onVideoSelected, removeReferences, locate: relink.locate});
  latest.current = {onVideoSelected, removeReferences, locate: relink.locate};
  const actions = useRef<CardActions>({
    select: (e, video) => latest.current.onVideoSelected(e, video),
    removeReference: (video) => latest.current.removeReferences(video.id ? [video.id] : []),
    locate: (id) => latest.current.locate(id),
  }).current;

  return (
    // under the top bar, over the margins the other pages have
    <div className='absolute inset-x-0 bottom-0 top-14 flex'>
      <GameSidebar
        games={games}
        selected={game}
        total={perGame.facets ? perGame.total : null}
        onSelect={(name) => requestVideos({game: name, sortBy})}
      >
        <TimelineRail years={library.facets?.years} selected={month} onSelect={setMonth} />
        <DiskUsage roots={storage.info?.overview.roots} cleanup={cleanup} />
      </GameSidebar>
    <div className='flex min-w-0 flex-auto flex-col'>
      <div className='flex flex-none flex-col gap-3 px-8 pb-4 pt-6'>
        <div className='flex flex-wrap items-center gap-x-4 gap-y-3'>
        <div className='mr-auto flex items-baseline gap-3'>
          <h1 className='page-title'>{t(TITLES[videoType] ?? videoType)}</h1>
          {size > 0 && <span className='text-sm text-muted'>{formatBytes(size)}</span>}
        </div>
        <LibraryToolbar
          sortBy={sortBy}
          onSort={(by) => requestVideos({game, sortBy: by})}
          text={text}
          favoritesOnly={favoritesOnly}
          filtering={filtering}
          onText={setText}
          onFavoritesOnly={setFavoritesOnly}
          onClear={clearFilters}
          onImport={() => setImporting(true)}
          missingOnly={missingOnly}
          onMissingOnly={setMissingOnly}
          missingCount={missingOnly ? (library.loading ? null : library.total) : missingCount.loading ? null : missingCount.total}
        />
        </div>
        {missingOnly && (
          <div role='status' className='text-sm text-muted'>
            {t('libraryMissingView')}
          </div>
        )}
        {probe && probe.pending > 0 && (
          <div role='status' className='text-sm text-muted'>
            {t(probe.paused ? 'libraryProbePaused' : 'libraryProbeWorking', {count: probe.pending})}
          </div>
        )}
        {storage.info && (
          <LowDiskNotice
            lowDisk={storage.info.overview.lowDisk}
            freeAfterEmptyingTrash={storage.info.overview.freeAfterEmptyingTrash}
            trashBytes={storage.info.overview.trash.bytes}
            trashItems={storage.info.overview.trash.items}
            busy={mutations.busy}
            onPreview={storage.requestPreview}
            onEmptyTrash={() => mutations.mutate('emptyTrash', [])}
            onOpenSettings={() => {
              window.location.hash = '#/settings/storage';
            }}
          />
        )}
        {storage.preview && (
          <PreviewList preview={storage.preview} running={storage.running} onRun={storage.run} onCancel={storage.dismissPreview} />
        )}
        {storage.lastRun && (
          <div role='status' className='text-sm'>
            {t('storageRunResult', {
              trashed: storage.lastRun.trashed,
              deleted: storage.lastRun.deleted,
              purged: storage.lastRun.purged,
              failed: storage.lastRun.failed.length,
            })}
          </div>
        )}
        {importing && <ImportDialog games={gameList} onClose={() => setImporting(false)} />}
        <LocateDialog relink={relink} />
        <RelinkNotice relink={relink} />
        {missingOnly && libraryCaps?.remux === true && <RemuxPanel remux={remux} names={missingNames} />}
        {(selected.size > 0 || mutations.busy || mutations.result) && (
          <SelectionBar
            length={selected.size}
            selectAll={() => setSelected(new Set((videos ?? []).map(selectionKey)))}
            unSelectAll={() => setSelected(new Set())}
            deleteSelected={() => onVideoDelete()}
            referenceCount={selectedReferences.length}
            deletableCount={deletable.length}
            onRemoveReferences={() => removeReferences(selectedReferences.map((v) => v.id!).filter(Boolean))}
            onMontage={montageClips.length > 0 ? createMontage : undefined}
            onFavorite={(value) => mutations.mutate(value ? 'favorite' : 'unfavorite', idsOf(selected, videos ?? []).ids)}
            onAddTag={(tag) => mutations.mutate('tagAdd', idsOf(selected, videos ?? []).ids, {tag})}
            busy={mutations.busy}
            progress={mutations.progress}
            result={mutations.result}
            onUndo={mutations.undo}
            onRetry={mutations.retryFailed}
            onDismiss={mutations.dismiss}
          />
        )}
      </div>

      {videos != null && videos.length === 0 && filtering && (
        <div className='flex flex-col items-center justify-center h-full gap-2' role='status'>
          <span>
            {text.trim() !== ''
              ? t('libraryNoResults', {text: text.trim()})
              : missingOnly && !favoritesOnly && month === null
                ? t('libraryMissingNone')
                : t('libraryNoResultsFilters')}
          </span>
          <button type='button' className='underline' onClick={clearFilters}>
            {t('libraryClearFilters')}
          </button>
        </div>
      )}

      {videos != null && videos.length === 0 && !filtering && (
        <div className='flex h-full items-center justify-center text-muted'>{t('libraryEmpty')}</div>
      )}

      {videos != null ? (
        <div
          ref={setCustomScrollParent}
          onScroll={(e) => {
            scroll.current = (e.target as HTMLElement).scrollTop;
          }}
          className='min-h-0 flex-auto overflow-y-auto px-8 pt-px'
        >
          <Virtuoso
            customScrollParent={customScrollParent ?? undefined}
            totalCount={rows.length}
            computeItemKey={(index) => rows[index]?.key ?? index}
            // the list the application pushed is whole; what is asked of the library comes by pages, as the user reaches the end
            endReached={() => (filtering ? library.loadMore() : askUnavailable && unavailable.loadMore())}
            overscan={600}
            itemContent={(index) => {
              const row = rows[index];
              if (!row) return null;
              if (row.kind === 'day') return <h2 className='pb-3 pt-1 text-[15px] font-semibold'>{dayName(row.date)}</h2>;
              return (
                <div className='grid' style={{gap: CARD_GAP, paddingBottom: CARD_GAP, gridTemplateColumns: `repeat(${columns}, minmax(0, 1fr))`}}>
                  {videos.slice(row.start, row.end).map((video) => (
                    <LibraryCard
                      key={selectionKey(video)}
                      video={video}
                      tab={videoType}
                      byDay={byDay}
                      checked={selected.has(selectionKey(video))}
                      canLocate={canLocate}
                      locating={relink.busyId !== null}
                      actions={actions}
                    />
                  ))}
                </div>
              );
            }}
          />
        </div>
      ) : (
        // loading spinner
        <div className='flex items-center justify-center h-full'>
          <svg
            className='animate-spin w-20 h-20'
            xmlns='http://www.w3.org/2000/svg'
            width='16'
            height='16'
            fill='currentColor'
            viewBox='0 0 16 16'
          >
            <path d='M11.534 7h3.932a.25.25 0 0 1 .192.41l-1.966 2.36a.25.25 0 0 1-.384 0l-1.966-2.36a.25.25 0 0 1 .192-.41zm-11 2h3.932a.25.25 0 0 0 .192-.41L2.692 6.23a.25.25 0 0 0-.384 0L.342 8.59A.25.25 0 0 0 .534 9z'></path>
            <path
              fillRule='evenodd'
              d='M8 3c-1.552 0-2.94.707-3.857 1.818a.5.5 0 1 1-.771-.636A6.002 6.002 0 0 1 13.917 7H12.9A5.002 5.002 0 0 0 8 3zM3.1 9a5.002 5.002 0 0 0 8.757 2.182.5.5 0 1 1 .771.636A6.002 6.002 0 0 1 2.083 9H3.1z'
            ></path>
          </svg>
        </div>
      )}
    </div>
    </div>
  );
});

export default VideosPage;
