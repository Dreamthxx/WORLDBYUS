"""Build the Boxsand mono foley bank. Run with Python 3 + NumPy, from any folder."""
from pathlib import Path
import wave

import numpy as np

RATE = 48000
DEST = Path(__file__).resolve().parents[2] / "Assets/Resources/BoxsandAudio"
DEST.mkdir(parents=True, exist_ok=True)
# Preserve the seed of each original recording when families are removed.
BANK = {"Cast": (.54, 419), "Stone": (.50, 469), "Strike": (.56, 479), "Dash": (.60, 499)}


def make(name, variation, seed):
    rng = np.random.default_rng(seed)
    n = int(RATE * BANK[name][0])
    t = np.arange(n) / RATE
    signal = np.zeros(n)

    def grain(start, attack, decay, low, high, strength, flutter=0.):
        # Random pressure filtered in bands. Each layer has an independent onset.
        length = min(n - int(start*RATE), int(RATE*(attack*4 + decay*7)))
        if length < 10:
            return
        freq = np.fft.rfftfreq(length, 1/RATE)
        spectrum = np.fft.rfft(rng.normal(size=length))
        band = ((1 + (low/(freq+.01))**6)*(1 + (freq/high)**6))**-.5
        x = np.fft.irfft(spectrum*band, n=length)
        x *= strength / (x.std()+1e-6)
        u = t[:length]
        x *= -np.expm1(-u/attack)*np.exp(-u/decay)
        if flutter:
            x *= np.interp(u, np.arange(0,u[-1]+.01,.005), rng.uniform(1-flutter,1+flutter,len(np.arange(0,u[-1]+.01,.005))))
        a = int(start*RATE)
        signal[a:a+length] += x

    def chips(start, span, count, level, damp=1):
        for k in range(count):
            p = rng.random()
            lo = rng.uniform(380,2100)*damp
            grain(start+p*span, .00018, rng.uniform(.0013,.0065),lo,lo*2.8,level*(1-.8*p))

    def breath(centre, width, peak, length, level):
        # A diffuse resonant band, without the pitch lock of an oscillator.
        bins = np.fft.rfftfreq(n, 1/RATE)
        band = np.exp(-.5*((bins-centre)/width)**2)
        hiss = np.fft.irfft(np.fft.rfft(rng.normal(size=n))*band,n=n)
        crest = np.exp(-.5*((t-peak)/np.where(t<peak,peak*.44,length))**2)
        signal[:] += level * crest * hiss / hiss.std()

    def body(start, decay, base, level):
        # Inharmonic modes of a stone struck once. No pitch envelope.
        for factor, weight in ((1.,1.), (1.46,.53), (2.65,.26), (4.28,.13)):
            freq = base*factor*rng.uniform(.94,1.06)
            u = np.maximum(0,t-start)
            signal[:] += level*weight*np.sin(2*np.pi*freq*u)*np.exp(-u*factor**.62/decay)*(-np.expm1(-u/.002))

    if name in ('Strike','Stone'):
        direct = name == 'Strike'
        grain(0,.0006,.009,420,3900 if direct else 2300,.46)
        grain(.002,.0015,.034,100,590,.6,.42)
        body(.001,.039,123 if direct else 86,.44)
        grain(.007,.004,.052,550,2450,.16,.67)
        chips(.014,.16,18 if direct else 9,.37 if direct else .25)
        if direct:
            grain(.001,.0004,.022,1750,2400,.28)
            grain(.002,.0006,.017,850,1310,.26)
    else:
        # The same cloth snap and turbulent wake apply to every launch.
        dash = name == 'Dash'
        # A short intake opens into a broad, descending air resonance. Its
        # early reflections share the stone room used for the contact sounds.
        # Hand contact, then air accelerates past the listener in a broad arc.
        grain(0,.001,.008,360,1190,.14)
        rise = .135 if dash else .074
        for j,centre in enumerate((420,680,1080,1640,1210,800,510,304)):
            peak = rise*(.39+j*.24)
            breath(centre, centre*.22, peak, .035+.004*j, .17 if j<6 else .12)
        breath(162,55,rise*1.42,.062,.24)
        breath(84,17,rise*1.65,.084,.16)
        breath(2920,720,rise,.035,.075)
        # A low, rough harmonic trace connects the elemental variants.
        for base in (161,242,327):
            breath(base,7,rise*1.5,.11,.045)
        if dash:
            breath(230,90,.139,.104,.42)
            breath(1280,415,.132,.051,.18)
        else:
            breath(358,20,.092,.114,.17)
            breath(534,24,.086,.13,.096)
        signal *= np.clip(t/.009,0,1)**2
    # Small shared space. Short, diffuse, progressively darker reflections.
    dry = signal.copy()
    for delay, gain in ((.017,.13),(.029,.087),(.046,.059),(.073,.036)):
        lag = int(RATE*(delay+rng.uniform(-.002,.002)))
        signal[lag:] += gain*dry[:-lag]
    room = rng.normal(size=n)*np.exp(-t/.089)
    room[t<.026]=0
    room = np.convolve(room,np.ones(14)/14,mode='same')
    room *= .21/np.linalg.norm(room)
    signal += np.fft.irfft(np.fft.rfft(dry,2*n)*np.fft.rfft(room,2*n),2*n)[:n]
    signal *= np.clip(t/.0007,0,1)*np.clip((t[-1]-t)/.032,0,1)**2
    level = np.max(np.abs(signal))
    signal = np.tanh(signal*1.36/level)*.91
    with wave.open(str(DEST/f"{name}{variation}.wav"),'wb') as out:
        out.setparams((1,2,RATE,0,'NONE','not compressed'))
        out.writeframes((signal*32767).astype('<i2').tobytes())


if __name__ == '__main__':
    for name, (_, seed) in BANK.items():
        for index in range(3):
            make(name,index,seed+index)
