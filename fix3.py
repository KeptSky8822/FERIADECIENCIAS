p = 'Assets/Script/ScoreDataHandler.cs'
s = open(p, encoding='utf-8').read()
lines = s.splitlines()
for i,l in enumerate(lines):
    if 'RankingCompartido' in l and 'sharedPath' in l and '=' in l:
        lines[i] = '        sharedPath = "\\\\\\\\" + hostIp + "\\\\RankingCompartido\\\\duel_leaderboard.json";'
        break
open(p,'w',encoding='utf-8').write('\n'.join(lines))
print('done')
