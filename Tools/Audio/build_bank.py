"""Build the Boxsand mono foley bank. Run with Python 3 + NumPy, from any folder."""
from pathlib import Path
import wave

import numpy as np

RATE = 48000
DEST = Path(__file__).resolve().parents[2] / "Assets/Resources/BoxsandAudio"
DEST.mkdir(parents=True, exist_ok=True)
# Preserve the seed of each original recording when families are removed.
BANK = {"Cast": (.54, 419), "Stone": (.50, 469), "Strike": (.56, 479), "Dash": (.60, 499)}


ACTORS = {"Boot": (.24, 601), "Paw": (.21, 611), "Hoof": (.23, 621),
          "Hop": (.26, 631), "Roll": (.76, 641), "Slide": (.59, 651),
          "Snarl": (.64, 661), "Snap": (.28, 671), "Grunt": (.42, 681),
          "Yelp": (.37, 691), "Rustle": (.35, 701)}
BANK.update(ACTORS)

KITCHEN = {"Chop": (.79, 731), "Hone": (.46, 741), "Board": (.71, 751),
           "Wok": (.78, 761), "Sizzle": (.79, 771), "Swing": (.42, 781),
           "Lintel": (1.21, 791), "Tread": (.87, 801)}
BANK.update(KITCHEN)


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

    if name == 'Lintel':
        grain(0,.004,.27,53,390,.47,.24)
        breath(93,172,.34,.24,.46)
        breath(368,271,.42,.18,.11)
        for i in range(6):
            a=.045+i*.097
            body(a,.083,90-i*4,.27)
            grain(a,.002,.039,220,1170,.21)
        body(.62,.15,52,.48)
    elif name == 'Tread':
        body(.002,.17,46,.86)
        body(.018,.094,85,.54)
        grain(.002,.001,.21,34,139,.55)
        grain(.043,.005,.071,143,680,.26)
        body(.087,.071,188,.12)
    elif name == 'Chop':
        # Short knife edge, open end grain, then the lower resonance of the bench.
        grain(0,.0003,.009,1250,6400,.36)
        body(.001,.044,375,.29)
        grain(.003,.0009,.034,135,740,.56,.24)
        body(.005,.108,130,.68)
        body(.016,.169,58,.68)
        grain(.024,.009,.122,37,112,.24)
        chips(.033,.13,13,.11,.68)
        body(.059,.062,612,.055)
    elif name == 'Hone':
        grain(.002,.004,.061,590,1900,.24,.55)
        breath(2750,570,.106,.047,.13)
        body(.014,.085,507,.20)
        body(.056,.10,221,.23)
        grain(.088,.01,.052,96,550,.25)
    elif name == 'Board':
        breath(148,92,.229,.17,.42)
        grain(.016,.032,.27,275,820,.23,.82)
        for a in (.042,.186,.282,.351):
            body(a,.058,105,.45)
            grain(a,.001,.018,290,1140,.19)
    elif name == 'Wok':
        grain(.001,.001,.024,185,1900,.44)
        body(.012,.165,68,.8)
        for mode,decay,level in [(119,.12,.48),(277,.17,.26),(611,.13,.13),(1069,.106,.08)]:
            body(.005,decay,mode,level)
        grain(.061,.004,.055,680,2400,.107,.58)
    elif name == 'Sizzle':
        breath(3250,1400,.167,.265,.17)
        grain(.02,.049,.31,610,4750,.18,.61)
        chips(.03,.68,99,.31,1.4)
        breath(279,120,.099,.145,.16)
    elif name == 'Swing':
        breath(91,41,.272,.045,.58)
        breath(423,151,.26,.04,.22)
        breath(1023,550,.286,.03,.112)
    elif name in ('Boot','Paw','Hoof','Hop','Rustle'):
        # Heel/toe, pad/claws, split hoof, and the paired hind feet of a rabbit.
        pitch, gap, grit = {'Boot': (119,.058,.18), 'Paw': (85,.027,.09),
                            'Hoof': (237,.019,.31), 'Hop': (188,.071,.08),
                            'Rustle': (127,.095,.07)}[name]
        for start, level in ((0,1), (gap,.62)):
            grain(start,.001,.023,pitch*.6,pitch*2.8,.48*level,.21)
            grain(start+.002,.002,.025,480,2050,grit*level,.62)
            if name == 'Hoof':
                body(start,.014,pitch,.46*level)
            if name == 'Paw':
                chips(start+.003,.025,4,.12,.54)
        if name == 'Boot':
            # Soft leather and cloth. Remove the narrow hard heel transient.
            signal *= .36
            grain(.004,.009,.044,115,490,.35,.28)
            grain(.016,.014,.039,640,1600,.085,.38)
            signal *= np.clip(t/.014,0,1)
        if name in ('Hop','Rustle'):
            grain(.018,.022,.071,470,3600,.22,.81)
    elif name in ('Roll','Slide'):
        grain(0,.025,.19,125,640,.31,.53)
        if name == 'Roll':
            for at, level in ((.06,.42),(.205,.88),(.34,.48),(.55,.41)):
                grain(at,.004,.048,60,245,level,.32)
                grain(at,.006,.046,550,2750,.23,.72)
        else:
            grain(.013,.021,.19,340,2700,.2,.72)
            chips(.02,.41,48,.26,.61)
    elif name == 'Snap':
        grain(0,.008,.039,175,1800,.26,.6)
        grain(.043,.001,.016,280,3500,.48)
        grain(.048,.001,.022,75,380,.66)
        body(.046,.017,180,.28)
    elif name in ('Snarl','Grunt','Yelp'):
        # Jittered glottal pulses with a noisy throat and two shifting formants.
        wolf = name == 'Snarl'
        base, peak, end, f1, f2 = {'Snarl': (72,113,61,382,1020),
                                    'Grunt': (144,229,97,638,1360),
                                    'Yelp': (246,494,189,740,1740)}[name]
        u = t/t[-1]
        crest = np.exp(-((u-.29)/.22)**2)
        hz = np.interp(u,[0,.29,.68,1],[base,peak,end,base])*(.93+.07*variation)
        jitter = np.interp(u,np.linspace(0,1,117),rng.normal(0,.075,117))
        phase = np.cumsum(hz*(1+jitter))/RATE
        throat = np.zeros(n)
        for i in range(1,32):
            f = i*hz
            resonance = np.exp(-((f-f1*(.82+.22*crest))/149)**2)
            resonance += .42*np.exp(-((f-f2)/260)**2)
            throat += np.sin(2*np.pi*i*phase+rng.uniform(-.4,.4))*(.53/i+resonance*.38)
        texture = np.interp(u,np.linspace(0,1,71),rng.uniform(.38,1,71))
        if wolf:
            texture *= .7+.3*np.sin(2*np.pi*phase*.35)
        signal += throat*texture*np.minimum(1,u*18)*np.maximum(0,1-u)**.78
        grain(.012,.022,.14 if wolf else .081,230,1350,.22,.7)
        grain(.04,.03,.13,1050,3120,.07,.8)
    elif name in ('Strike','Stone'):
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


def actor_preview():
    """A short contact sequence for comparing the dry foley and creature calls."""
    events = [(0,'Boot',.165),(.28,'Boot',.165),(.62,'Roll',.7),(1.5,'Slide',.65),
              (2.4,'Paw',.17),(2.55,'Paw',.20),(2.68,'Paw',.225),(2.83,'Snarl',.86),
              (3.22,'Snap',.74),(3.5,'Paw',.225),(3.91,'Yelp',.54),
              (4.6,'Boot',.12),(4.8,'Grunt',.66),(5.43,'Hoof',.17),(5.58,'Hoof',.17),
              (5.86,'Hoof',.17),(6.3,'Rustle',.37),(6.5,'Hop',.075),(6.84,'Hop',.075)]
    track = np.zeros(int(7.4*RATE))
    for index, (at, name, gain) in enumerate(events):
        with wave.open(str(DEST/f"{name}{index%3}.wav"),"rb") as src:
            sample = np.frombuffer(src.readframes(src.getnframes()),dtype="<i2")
        offset = int(at*RATE)
        track[offset:offset+len(sample)] += sample*gain
    path = Path(__file__).resolve().parents[2]/"Preview/EntitySound.wav"
    with wave.open(str(path),"wb") as out:
        out.setparams((1,2,RATE,0,'NONE','not compressed'))
        out.writeframes(np.clip(track,-32767,32767).astype("<i2").tobytes())


def kitchen_preview():
    events = [(0,'Hone',.28),(.58,'Swing',.38),(.91,'Chop',.89),
              (2.04,'Hone',.36),(2.81,'Swing',.35),(3.14,'Chop',.88),
              (3.97,'Swing',.38),(4.30,'Chop',.95),(5.65,'Board',.48),
              (6.35,'Wok',.68),(6.46,'Sizzle',.23)]
    track = np.zeros(8*RATE)
    for i,(at,name,gain) in enumerate(events):
        with wave.open(str(DEST/f"{name}{i%3}.wav"),"rb") as src:
            data = np.frombuffer(src.readframes(src.getnframes()),dtype="<i2")
        start = int(at*RATE)
        track[start:start+len(data)] += gain*data
    assert np.max(np.abs(track)) < 32767
    with wave.open(str(DEST.parents[2]/"Preview/ChefSound.wav"),"wb") as out:
        out.setparams((1,2,RATE,0,'NONE','not compressed'))
        out.writeframes(track.astype('<i2').tobytes())


if __name__ == '__main__':
    for name, (_, seed) in BANK.items():
        for index in range(3):
            make(name,index,seed+index)
    actor_preview()
    kitchen_preview()
