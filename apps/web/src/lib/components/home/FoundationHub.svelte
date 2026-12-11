<script lang="ts">
  let selectedRegion = '';
  let activeSlide = 0;

  const cards = [
    {
      kicker: 'News',
      title: 'The stories defining our week',
      text: 'Stream verified reporting, investigative journalism, and breaking dispatches from correspondents around the globe.',
      href: '/news',
      icon: 'news'
    },
    {
      kicker: 'Podcasts',
      title: 'Listen to our latest briefings',
      text: 'In-depth narrative audio, investigative multi-part series, and expert discussions on global politics, culture, and science.',
      href: '/podcasts',
      icon: 'podcasts'
    },
    {
      kicker: 'Trending',
      title: 'What audiences are into now',
      text: 'Explore the most read reports, shared perspectives, and active conversations resonating across the Arabic Diraco audience.',
      href: '/discover',
      icon: 'trending'
    },
    {
      kicker: 'Audio',
      title: 'Audio to play next',
      text: 'Seamless acoustic storytelling, high-fidelity music recordings, soundscapes, and curated listening journeys.',
      href: '/audio',
      icon: 'audio'
    },
    {
      kicker: 'Books',
      title: 'Books worth your time',
      text: 'Thoughtfully curated reading recommendations, literature reviews, and conversations with influential authors.',
      href: '/books',
      icon: 'books'
    },
    {
      kicker: 'On air',
      title: 'Live radio',
      text: 'Real-time live station broadcasts, international news coverage, and curated sound 24 hours a day, 7 days a week.',
      href: '/radio',
      icon: 'radio'
    }
  ];

  const slides = [
    {
      subhead: 'Featured investigations',
      title: 'Deep-dive reporting and investigative series uncovering stories that shape communities worldwide.',
      btnText: 'Read stories',
      btnHref: '/news',
      image: '/images/conference.jpg',
      tabLabel: 'Investigative News'
    },
    {
      subhead: 'Audio briefings & podcasts',
      title: 'Listen to our latest briefings, original narrative series, and critical conversations with leading thinkers.',
      btnText: 'Listen now',
      btnHref: '/podcasts',
      image: '/images/mother-daughter.jpg',
      tabLabel: 'Latest Podcasts'
    },
    {
      subhead: 'Global radio & audio',
      title: 'Continuous live broadcasts from independent studios and music producers streaming around the clock.',
      btnText: 'Tune in live',
      btnHref: '/radio',
      image: '/images/hero-children-bg.jpg',
      tabLabel: 'Live Radio'
    }
  ];

  const regions = [
    'Global Edition',
    'North America',
    'Europe & United Kingdom',
    'Asia Pacific',
    'Latin America & Caribbean',
    'Middle East & North Africa',
    'Sub-Saharan Africa'
  ];

  const stories = [
    {
      label: 'Investigative Podcast',
      title: 'The Evolution of Long-Form Audio in Digital Storytelling',
      text: 'How sound designers and journalists craft immersive narrative audio that captivates audiences and unpacks complex global issues.',
      href: '/podcasts'
    },
    {
      label: 'Broadcast Briefing',
      title: 'Global Voices: Local Radio Stations Expanding International Reach',
      text: 'Independent community radio networks partner with Arabic Diraco to amplify local perspectives and verified reporting on an international stage.',
      href: '/radio'
    }
  ];

  function handleSearch(e: Event) {
    e.preventDefault();
    window.location.href = selectedRegion ? `/discover?region=${encodeURIComponent(selectedRegion)}` : '/discover';
  }
</script>

<div class="hub">
  <!-- Find what you need -->
  <section class="hub-section" aria-labelledby="find-title">
    <p class="ad-kicker">Find what you need</p>
    <h2 id="find-title" class="hub-title">The stories defining our week, investigative podcasts, and live broadcasts from around the world.</h2>

    <div class="ad-cards hub-cards">
      {#each cards as card}
        <a href={card.href} class="ad-card">
          <span class="ad-icon" aria-hidden="true">
            {#if card.icon === 'news'}
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M4 22h16a2 2 0 0 0 2-2V4a2 2 0 0 0-2-2H8a2 2 0 0 0-2 2v16a2 2 0 0 1-2 2Zm0 0a2 2 0 0 1-2-2v-9c0-1.1.9-2 2-2h2" /><path d="M18 14h-8m8-4h-8m4-4h-4" /></svg>
            {:else if card.icon === 'podcasts'}
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M3 18v-6a9 9 0 0 1 18 0v6" /><path d="M21 19a2 2 0 0 1-2 2h-1a2 2 0 0 1-2-2v-3a2 2 0 0 1 2-2h3zM3 19a2 2 0 0 0 2 2h1a2 2 0 0 0 2-2v-3a2 2 0 0 0-2-2H3z" /></svg>
            {:else if card.icon === 'trending'}
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="23 6 13.5 15.5 8.5 10.5 1 18" /><polyline points="17 6 23 6 23 12" /></svg>
            {:else if card.icon === 'audio'}
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M9 18V5l12-2v13" /><circle cx="6" cy="18" r="3" /><circle cx="18" cy="16" r="3" /></svg>
            {:else if card.icon === 'books'}
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M2 3h6a4 4 0 0 1 4 4v14a3 3 0 0 0-3-3H2z" /><path d="M22 3h-6a4 4 0 0 0-4 4v14a3 3 0 0 1 3-3h7z" /></svg>
            {:else}
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="2" /><path d="M16.24 7.76a6 6 0 0 1 0 8.49m-8.48-.01a6 6 0 0 1 0-8.49m11.31-2.82a10 10 0 0 1 0 14.14m-14.14 0a10 10 0 0 1 0-14.14" /></svg>
            {/if}
          </span>
          <span class="card-kicker">{card.kicker}</span>
          <h3>{card.title}</h3>
          <p>{card.text}</p>
          <span class="card-more">View all <span aria-hidden="true">&rarr;</span></span>
        </a>
      {/each}
    </div>
  </section>

  <!-- Connect with bureaus -->
  <section class="hub-section" aria-labelledby="connect-title">
    <h2 id="connect-title" class="hub-title">Connect with global bureaus &amp; stations</h2>
    <p class="hub-text">
      Arabic Diraco reaches audiences worldwide through our network of international bureaus, independent correspondents, and partner stations operating across more than 32 countries.
    </p>
    <form class="connect-form" on:submit={handleSearch}>
      <div class="ad-field connect-field">
        <label for="region">Region</label>
        <select id="region" bind:value={selectedRegion} class="ad-input">
          <option value="">Select a region</option>
          {#each regions as reg}
            <option value={reg}>{reg}</option>
          {/each}
        </select>
      </div>
      <button type="submit" class="ad-btn ad-btn--outline ad-btn--auto">Search</button>
    </form>
  </section>

  <!-- Featured programs -->
  <section class="hub-section" aria-labelledby="programs-title">
    <h2 id="programs-title" class="hub-title">Featured programs</h2>
    <div class="ad-chips" role="tablist" aria-label="Featured programs">
      {#each slides as item, idx}
        <button
          type="button"
          class="ad-chip"
          class:active={activeSlide === idx}
          role="tab"
          id="program-tab-{idx}"
          aria-controls="program-panel"
          aria-selected={activeSlide === idx}
          on:click={() => (activeSlide = idx)}
        >
          {item.tabLabel}
        </button>
      {/each}
    </div>

    <div class="program" id="program-panel" role="tabpanel" aria-labelledby="program-tab-{activeSlide}">
      <img src={slides[activeSlide].image} alt="" class="program-img" />
      <div class="program-body">
        <p class="ad-kicker">{slides[activeSlide].subhead}</p>
        <p class="program-title">{slides[activeSlide].title}</p>
        <a href={slides[activeSlide].btnHref} class="ad-btn ad-btn--auto">{slides[activeSlide].btnText}</a>
      </div>
    </div>
  </section>

  <!-- Featured stories -->
  <section class="hub-section" aria-labelledby="stories-title">
    <p class="ad-kicker">Featured stories</p>
    <h2 id="stories-title" class="hub-title">Read the latest reporting, analysis, and dispatches from Arabic Diraco journalists.</h2>

    <div class="stories">
      <a href="/news" class="ad-card story-lead">
        <img src="/images/conference.jpg" alt="Global Journalism Summit" class="story-img" />
        <div class="story-body">
          <span class="card-kicker">Today's lead story</span>
          <h3>Independent Journalism and the Future of Global Public Media</h3>
          <p>Investigative reporters and international newsrooms come together to examine the critical stories defining our week.</p>
          <span class="card-more">Read more <span aria-hidden="true">&rarr;</span></span>
        </div>
      </a>
      <div class="story-list">
        {#each stories as story}
          <a href={story.href} class="ad-card">
            <span class="card-kicker">{story.label}</span>
            <h3>{story.title}</h3>
            <p>{story.text}</p>
            <span class="card-more">Read more <span aria-hidden="true">&rarr;</span></span>
          </a>
        {/each}
      </div>
    </div>
  </section>
</div>

<style>
  .hub {
    max-width: 72rem;
    margin: 0 auto;
    padding: 0 1.25rem;
  }

  .hub-section {
    padding: 2.5rem 0;
    border-bottom: 1px solid var(--ad-line);
  }

  .hub-section:last-child {
    border-bottom: none;
  }

  .hub-title {
    margin: 0 0 1.25rem;
    max-width: 48rem;
    font-family: var(--ad-heading-font);
    font-weight: 600;
    font-size: 1.375rem;
    line-height: 1.3;
    color: var(--ad-navy);
  }

  .hub-text {
    margin: -0.5rem 0 1.25rem;
    max-width: 44rem;
    font-size: 0.9375rem;
    line-height: 1.6;
    color: var(--ad-muted);
  }

  .hub-cards {
    grid-template-columns: repeat(3, minmax(0, 1fr));
  }

  .card-kicker {
    margin-top: 0.5rem;
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.04em;
    text-transform: uppercase;
    color: var(--ad-muted);
  }

  .story-body .card-kicker,
  .story-list .card-kicker {
    margin-top: 0;
  }

  .card-more {
    margin-top: auto;
    padding-top: 0.5rem;
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--ad-palm);
  }

  .connect-form {
    display: flex;
    align-items: flex-end;
    flex-wrap: wrap;
    gap: 0.75rem;
  }

  .connect-field {
    flex: 0 1 22rem;
  }

  .connect-form .ad-btn {
    min-height: 3rem;
  }

  .program {
    display: grid;
    grid-template-columns: 1fr 1fr;
    margin-top: 1.25rem;
    border: 1px solid var(--ad-line);
    border-radius: 12px;
    overflow: hidden;
    background: #ffffff;
  }

  .program-img {
    width: 100%;
    height: 100%;
    min-height: 16rem;
    object-fit: cover;
    display: block;
  }

  .program-body {
    padding: 2rem;
    display: flex;
    flex-direction: column;
    justify-content: center;
    align-items: flex-start;
    gap: 0.5rem;
  }

  .program-title {
    margin: 0 0 1rem;
    font-family: var(--ad-heading-font);
    font-weight: 600;
    font-size: 1.25rem;
    line-height: 1.35;
    color: var(--ad-navy);
  }

  .stories {
    display: grid;
    grid-template-columns: 1.2fr 1fr;
    gap: 1rem;
  }

  .story-lead {
    padding: 0;
    overflow: hidden;
  }

  .story-img {
    width: 100%;
    aspect-ratio: 16 / 9;
    object-fit: cover;
    display: block;
  }

  .story-body {
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
    padding: 1.25rem;
    flex: 1;
  }

  .story-list {
    display: flex;
    flex-direction: column;
    gap: 1rem;
  }

  .story-list .ad-card {
    flex: 1;
  }

  @media (max-width: 900px) {
    .hub-cards {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }

    .program,
    .stories {
      grid-template-columns: minmax(0, 1fr);
    }

    .program-img {
      min-height: 0;
      aspect-ratio: 16 / 9;
    }
  }

  @media (max-width: 640px) {
    .hub-section {
      padding: 2rem 0;
    }

    .hub-title {
      font-size: 1.25rem;
    }

    .program-body {
      padding: 1.25rem;
    }

    .program {
      margin-inline: -1.25rem;
      border-radius: 0;
      border-inline: 0;
    }

    .connect-field {
      flex: 1 1 100%;
    }

    .connect-form .ad-btn {
      width: 100%;
    }

    /* Story cards become one swipeable row on mobile */
    .stories {
      display: flex;
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      scrollbar-width: none;
      margin: 0 -1.25rem;
      padding: 0 1.25rem;
      scroll-padding-left: 1.25rem;
    }

    .stories::-webkit-scrollbar {
      display: none;
    }

    .story-list {
      display: contents;
    }

    .stories > .ad-card,
    .story-list > .ad-card {
      flex: 0 0 78%;
      max-width: 18rem;
      scroll-snap-align: start;
    }
  }
</style>
