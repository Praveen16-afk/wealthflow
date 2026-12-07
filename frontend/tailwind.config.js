/** @type {import('tailwindcss').Config} */
export default {
  content: [
    "./index.html",
    "./src/**/*.{js,ts,jsx,tsx}",
  ],
  theme: {
    extend: {
      colors: {
        navy: {
          900: '#0B1D3A',
          800: '#102A4A',
          700: '#153E6E',
          600: '#1A558A',
        },
        teal: {
          500: '#0D9488',
          600: '#0F766E',
          700: '#115E59',
        },
        warm: {
          50: '#FDFBF7',
          100: '#F7F3EB',
          200: '#EDE4D3',
        }
      },
      fontFamily: {
        sans: ['Inter', 'system-ui', 'sans-serif'],
      },
    },
  },
  plugins: [],
}