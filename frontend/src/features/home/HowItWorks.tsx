import Box from '@mui/material/Box';
import Typography from '@mui/material/Typography';
import { PenLine, Plus, Share2 } from 'lucide-react';

const steps = [
  { icon: Plus, title: 'Create', text: 'Give your board a name. That is all it needs.' },
  { icon: Share2, title: 'Share', text: 'Copy the link and send it to your team.' },
  { icon: PenLine, title: 'Draw together', text: 'Everyone works on the same board at once.' },
];

export function HowItWorks() {
  return (
    <Box
      component="ol"
      sx={{
        display: 'grid',
        gridTemplateColumns: { xs: '1fr', sm: 'repeat(3, 1fr)' },
        gap: { xs: 2.5, sm: 4 },
        p: 0,
        m: 0,
        listStyle: 'none',
      }}
    >
      {steps.map(({ icon: Icon, title, text }, index) => (
        <Box key={title} component="li" sx={{ display: 'flex', gap: 2 }}>
          <Box
            sx={{
              display: 'grid',
              placeItems: 'center',
              flexShrink: 0,
              width: 44,
              height: 44,
              borderRadius: '12px',
              color: 'primary.main',
              backgroundColor:
                'color-mix(in srgb, var(--mui-palette-primary-main) 12%, transparent)',
            }}
          >
            <Icon size={22} aria-hidden />
          </Box>
          <Box>
            <Typography variant="h3" component="h2">
              {index + 1}. {title}
            </Typography>
            <Typography sx={{ color: 'text.secondary' }}>{text}</Typography>
          </Box>
        </Box>
      ))}
    </Box>
  );
}
