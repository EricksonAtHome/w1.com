import type { SiteBlock } from '@arabicdiraco/sdk';

/**
 * Ready-made sets of page sections. They hold example text to rewrite and empty places for real facts: prices,
 * customer quotes and partners are never invented here. Pictures are the product sites' own drawings in
 * /illustrations; upload your own to replace them.
 */
export interface BlockTemplate {
  key: string;
  label: string;
  help: string;
  blocks: () => SiteBlock[];
}

export const blockTemplates: BlockTemplate[] = [
  {
    key: 'insurance-header',
    label: 'Insurance header (split)',
    help:
      'Split header: the page title, label and summary on a dark panel, and a picture with small status cards showing ' +
      'how a claim moves along. The card lines only illustrate the steps: rewrite them, and never use real customer ' +
      'names. Without a picture a soft relief drawing is shown. Replaces the page\'s header if you agree.',
    blocks: () => [
      {
        type: 'hero',
        variant: 'split',
        buttonLabel: 'Get a quote',
        buttonHref: '/contact',
        body: 'Questions about your cover?',
        linkLabel: 'Talk to us',
        linkHref: '/contact',
        items: [
          { title: 'Water damage claim', text: 'Home insurance' },
          { title: 'Claim received', value: '09:12' },
          { title: 'Photos checked', note: 'Complete', value: '09:20' },
          { title: 'Repair visit booked', value: 'Today' },
          { title: 'Sending an update to the policyholder', featured: true }
        ]
      }
    ]
  },
  {
    key: 'payments',
    label: 'Payment app landing page',
    help:
      'Large header, payment methods, benefits, all-in-one platform, partner band, plans, customer quotes and questions. ' +
      'The page title, label and summary are the header text. Check every claim, enter your real prices, and only add ' +
      'quotes from customers who agreed to be named. Payment services may need a licence: see the regulatory register.',
    blocks: () => [
      {
        type: 'hero',
        variant: 'cover',
        buttonLabel: 'Talk to sales',
        buttonHref: '/contact',
        items: [{ title: 'Coffee House', text: 'Payment completed', value: 'AED 36.17' }]
      },
      {
        type: 'showcase',
        heading: 'Every way your customers want to pay',
        intro: 'Take payments in store, online and on the go, and follow every one of them in one place.',
        items: [
          { title: 'Tap to pay', imageUrl: '/illustrations/card.svg' },
          { title: 'Mobile banking', imageUrl: '/illustrations/phone-balance.svg', featured: true },
          { title: 'QR payments', imageUrl: '/illustrations/qr.svg' }
        ]
      },
      {
        type: 'tabs',
        heading: 'Why businesses choose us',
        intro: 'Built around what matters when money moves.',
        imageUrl: '/illustrations/phone-keypad.svg',
        items: [
          { title: 'Security and buyer protection', text: 'Describe how payments are protected and how disputes are handled.', href: '/contact', buttonLabel: 'Learn more' },
          { title: 'Flexible payments', text: 'Describe the payment methods and currencies your customers can use.', href: '/contact', buttonLabel: 'Learn more' },
          { title: 'Pay later or on time', text: 'Describe instalments or payment terms, where the law allows them.', href: '/contact', buttonLabel: 'Learn more' },
          { title: 'Cashback and offers', text: 'Describe the rewards customers get.', href: '/contact', buttonLabel: 'Learn more' }
        ]
      },
      {
        type: 'features',
        heading: 'One platform for the whole payment process',
        intro: 'From the moment a customer pays to the moment the money reaches your account.',
        items: [
          { title: 'Payments across many gateways', text: 'Connect the payment providers you already use and add new ones without changing your checkout.' },
          { title: 'Tap to pay on a phone', text: 'Accept card payments with nothing more than a phone.', imageUrl: '/illustrations/phone-balance.svg' },
          { title: 'Split a bill in seconds', text: 'Let a group share one bill, each paying their own part.', imageUrl: '/illustrations/receipt.svg' },
          { title: 'Faster payouts', text: 'See what you are paid and when it arrives.', imageUrl: '/illustrations/phone-keypad.svg' }
        ]
      },
      {
        type: 'band',
        heading: 'A partner for businesses everywhere',
        intro: 'Shops, restaurants and online stores of every size.',
        items: [
          { title: 'Retail', text: 'Shops and chains' },
          { title: 'Hospitality', text: 'Restaurants and cafés' },
          { title: 'Online stores', text: 'Web shops and apps' },
          { title: 'Services', text: 'Bookings and subscriptions' }
        ],
        body: 'Take every payment method with one checkout',
        buttonLabel: 'Get started',
        buttonHref: '/contact'
      },
      {
        type: 'pricing',
        heading: 'Choose a plan',
        intro: 'Plans that grow with your business.',
        monthlyLabel: 'Monthly',
        yearlyLabel: 'Yearly',
        items: [
          { title: 'Starter', text: 'For small businesses taking their first payments.', list: ['Card and QR payments', 'Payment links', 'Email support'], buttonLabel: 'Get started', href: '/contact' },
          { title: 'Professional', text: 'For growing businesses with more volume.', list: ['Everything in Starter', 'Multiple gateways', 'Reports and exports', 'Priority support'], buttonLabel: 'Get started', href: '/contact', featured: true },
          { title: 'Enterprise', text: 'For large businesses with their own needs.', list: ['Everything in Professional', 'Dedicated account manager', 'Custom integrations'], buttonLabel: 'Talk to sales', href: '/contact' }
        ]
      },
      {
        type: 'testimonials',
        heading: 'What our customers say',
        items: []
      },
      {
        type: 'faq',
        heading: 'Questions people ask',
        items: [
          { title: 'Which payment methods can I accept?', text: 'List the payment methods and countries you support.' },
          { title: 'Are there set-up or hidden fees?', text: 'List every fee, or link to your pricing.' },
          { title: 'How is my money kept safe?', text: 'Explain how payments and accounts are protected.' },
          { title: 'Can I take payments from other countries?', text: 'List the countries and currencies you support.' }
        ],
        body: 'Have a different question?',
        buttonLabel: 'Ask us',
        buttonHref: '/contact'
      }
    ]
  }
];
