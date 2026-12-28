namespace OFFalloutEditor
{
    public static partial class LipText
    {
        // Letters to sounds: left[letters]right=sounds, the first rule that fits wins. After the public rules of the US Naval Research
        // Laboratory (report 7948, 1976), with changes. _ edge of the word, # vowels, : any consonants, ^ one consonant, . voiced consonant,
        // + e i y, % ending like -e -er -ed -ing, & hissing sound, @ consonant that swallows the y of a long u.
        private static readonly string[] rules =
        {
            "_[A]_=AX;_[ARE]_=AA R;_[AR]O=AX R;[AR]#=EH R;^[AS]#=EY S;[A]WA=AX;[AW]=AO;_:[ANY]=EH N IY;[A]^+#=EY;#:[ALLY]=AX L IY;" +
            "_[AL]#=AX L;[AGAIN]=AX G EH N;#:[AG]E=IH JH;[A]^+:#=AE;_:[A]^+_=EY;[A]^%=EY;_[ARR]=AX R;[ARR]=AE R;_:[AR]_=AA R;[AR]_=ER;" +
            "[AR]=AA R;[AIR]=EH R;[AI]=EY;[AY]=EY;[AU]=AO;#:[AL]_=AX L;#:[ALS]_=AX L Z;[ALK]=AO K;[AL]^=AO L;_:[ABLE]=EY B AX L;" +
            "[ABLE]=AX B AX L;[ANG]+=EY N JH;_[A]^^=AE;#:[AN]_=AX N;[ACHE]=EY K;[A]CH=AE;W[A]SH=AA;W[A]T=AA;W[A]N=AA;Q[UA]=W AA;[A]=AE;",
            "_[BE]^#=B IH;[BEING]=B IY IH NG;_[BOTH]_=B OW TH;_[BUS]#=B IH Z;[BUIL]=B IH L;M[B]_=;[BT]_=T;[BB]=B;[B]=B;",
            "_[CH]^=K;^E[CH]=K;[CH]=CH;_S[CI]#=S AY;[CI]A=SH;[CI]O=SH;[CI]EN=SH;[C]+=S;[CK]=K;[COM]%=K AH M;[CC]+=K S;[CC]=K;S[CH]=K;[C]=K;",
            "#:[DED]_=D IH D;.E[D]_=D;#:^E[D]_=T;_[DE]^#=D IH;_[DO]_=D UW;_[DOES]=D AH Z;_[DOING]=D UW IH NG;_[DOW]=D AW;[DU]A=JH UW;" +
            "[DGE]=JH;[DG]=JH;[DD]=D;[DJ]=JH;[D]=D;",
            "#:[E]_=;':^[E]_=;_:[E]_=IY;#[ED]_=D;#:[E]D_=;[EV]ER=EH V;[E]^%=IY;[ERI]#=IY R IY;[ERI]=EH R IH;#:[ER]#=ER;[ER]#=EH R;" +
            "[ER]=ER;_[EVEN]=IY V EH N;#:[E]W=;@[EW]=UW;[EW]=Y UW;[E]O=IY;#:&[ES]_=IH Z;#:[E]S_=;#:[ELY]_=L IY;#:[EMENT]=M EH N T;" +
            "[EFUL]=F UH L;[EE]=IY;[EARN]=ER N;_[EAR]^=ER;[EAD]=EH D;#:[EA]_=IY AX;[EA]SU=EH;[EA]TH=EH;[EA]VY=EH;[EA]=IY;[EIGH]=EY;" +
            "[EI]=IY;_[EYE]=AY;[EY]=IY;[EU]=Y UW;#:[EN]_=AX N;#:[EL]_=AX L;#:[ET]_=IH T;_[EX]#=IH G Z;[E]=EH;",
            "[FUL]=F UH L;[FF]=F;[F]=F;",
            "[GIV]=G IH V;_[G]I^=G;[GE]T=G EH;SU[GGES]=G JH EH S;[GG]=G;_B#[G]=G;[G]+=JH;[GREAT]=G R EY T;#[GH]_=;#[GH]T=;#[GH]=;_[GH]=G;" +
            "_[GN]=N;[GN]_=N;[GU]E=G;[GU]I=G;[GU]A=G W;[GUE]_=G;[G]=G;",
            "_[HAV]=HH AE V;_[HERE]=HH IY R;_[HOUR]=AW ER;[HOW]=HH AW;_R[H]=;X[H]=;[H]#=HH;[H]=;",
            "_[IN]=IH N;_[I]_=AY;[IN]D=AY N;[IER]=IY ER;#:R[IED]=IY D;[IED]_=AY D;[IEN]=IY EH N;[IE]T=AY EH;_:[I]%=AY;[I]%=IY;[IE]=IY;" +
            "[I]^+:#=IH;[IR]#=AY R;[IZ]%=AY Z;[IS]%=AY Z;[I]D%=AY;+^[I]^+=IH;[I]T%=AY;#:^[I]^+=IH;[I]^+=AY;[IR]=ER;[IGH]=AY;[ILD]_=AY L D;" +
            "[IGN]_=AY N;[IGN]^=AY N;[IGN]%=AY N;[IQUE]=IY K;[I]=IH;",
            "[J]=JH;", "_[K]N=;[KK]=K;[K]=K;",
            "[LO]C#=L OW;L[L]=;#:^[L]%=AX L;[LEAD]=L IY D;[L]=L;",
            "[MOV]=M UW V;[MM]=M;_[MC]=M AX K;M[N]_=;[M]=M;",
            "E[NG]+=N JH;[NG]R=NG G;[NG]#=NG G;[NGL]%=NG G AX L;[NG]=NG;[NK]=NG K;_[NOW]_=N AW;[NN]=N;[N]=N;",
            "[OF]_=AX V;[OROUGH]=ER OW;#:[OR]_=ER;#:[ORS]_=ER Z;[OR]=AO R;_[ONE]=W AH N;[OW]=OW;_[OVER]=OW V ER;[OV]=AH V;[O]^%=OW;" +
            "[O]^EN=OW;[O]^I#=OW;[OL]D=OW L;[OUGHT]=AO T;[OUGH]=AH F;_[OU]=AW;H[OU]S#=AW;[OUS]=AX S;[OUR]=AO R;[OULD]=UH D;^[OU]^L=AH;" +
            "[OUP]=UW P;[OU]=AW;[OY]=OY;[OING]=OW IH NG;[OI]=OY;[OOR]=AO R;[OOK]=UH K;[OOD]=UH D;[OO]=UW;[O]E=OW;[O]_=OW;[OA]=OW;" +
            "_[ONLY]=OW N L IY;_[ONCE]=W AH N S;[ON']T=OW N;C[O]N=AA;[O]NG=AO;_:^[O]N=AH;I[ON]=AX N;#:[ON]_=AX N;#^[ON]=AX N;[O]ST_=OW;" +
            "[OFF]=AO F;[OF]^=AO F;[OTHER]=AH DH ER;[OSS]_=AO S;#:^[OM]=AH M;[O]=AA;",
            "[PH]=F;[PEOP]=P IY P;[POW]=P AW;[PUT]_=P UH T;_[PS]=S;_[PN]=N;[PP]=P;[P]=P;",
            "[QUAR]=K W AO R;[QU]=K W;[Q]=K;",
            "_[RE]^#=R IY;[RR]=R;_[RH]=R;[R]=R;",
            "[SH]=SH;#[SION]=ZH AX N;[SOME]=S AH M;#[SUR]#=ZH ER;[SUR]#=SH ER;#[SU]#=ZH UW;#[SSU]#=SH UW;#[SED]_=Z D;#[S]#=Z;[SAID]=S EH D;" +
            "^[SION]=SH AX N;[S]S=;.[S]_=Z;#:.E[S]_=Z;#:^##[S]_=Z;#:^#[S]_=S;U[S]_=S;_:#[S]_=Z;_[SCH]=S K;[S]C+=;#[SM]=Z M;#[SN]'=Z AX N;" +
            "[STLE]=S AX L;[S]=S;",
            "_[THE]_=DH AX;[TO]_=T UW;[THAT]_=DH AE T;_[THIS]_=DH IH S;_[THEY]=DH EY;_[THERE]=DH EH R;[THER]=DH ER;[THEIR]=DH EH R;" +
            "_[THAN]_=DH AE N;_[THEM]_=DH EH M;_[THESE]_=DH IY Z;_[THEN]=DH EH N;[THROUGH]=TH R UW;[THOSE]=DH OW Z;[THOUGH]_=DH OW;" +
            "_[THUS]=DH AH S;[TH]=TH;#:[TED]_=T IH D;S[TI]#N=CH;[TI]O=SH;[TI]A=SH;[TIEN]=SH AX N;[TUR]#=CH ER;[TU]A=CH UW;_[TWO]=T UW;" +
            "[TCH]=CH;[TT]=T;[T]=T;",
            "_[UN]I=Y UW N;_[UN]=AH N;_[UPON]=AX P AO N;@[UR]#=UH R;[UR]#=Y UH R;[UR]=ER;[U]^_=AH;[U]^^=AH;[UY]=AY;_G[U]#=;G[U]%=;" +
            "G[U]#=W;#N[U]=Y UW;@[U]=UW;[U]=Y UW;",
            "[VIEW]=V Y UW;[VV]=V;[V]=V;",
            "_[WERE]=W ER;[WHERE]=W EH R;[WHAT]=W AH T;[WHOL]=HH OW L;[WHO]=HH UW;[WH]=W;[WARR]=W AO R;[WAR]=W AO R;[WOR]^=W ER;[WR]=R;[W]=W;",
            "_[X]=Z;[X]=K S;",
            "[YOUNG]=Y AH NG;_[YOU]=Y UW;_[YES]=Y EH S;_[Y]=Y;#:^[Y]_=IY;#:^[Y]I=IY;_:[Y]_=AY;_:[Y]#=AY;_:[Y]^+:#=IH;_:[Y]^#=AY;[Y]=IH;",
            "[ZZ]=Z;[Z]=Z;"
        };

        // Words the rules get wrong. Endings (-s -ed -ing -er -ly) are taken off before looking here.
        private const string exceptions =
            "a=AX;the=DH AX;of=AX V;to=T UW;and=AE N D;you=Y UW;your=Y AO R;yours=Y AO R Z;yourself=Y ER S EH L F;i=AY;is=IH Z;was=W AH Z;" +
            "are=AA R;were=W ER;been=B IH N;have=HH AE V;has=HH AE Z;had=HH AE D;his=HH IH Z;as=AE Z;do=D UW;does=D AH Z;done=D AH N;" +
            "don't=D OW N T;won't=W OW N T;can't=K AE N T;ain't=EY N T;isn't=IH Z AX N T;wasn't=W AH Z AX N T;doesn't=D AH Z AX N T;" +
            "said=S EH D;says=S EH Z;what=W AH T;who=HH UW;whom=HH UW M;whose=HH UW Z;where=W EH R;there=DH EH R;their=DH EH R;they=DH EY;" +
            "one=W AH N;two=T UW;four=F AO R;eight=EY T;once=W AH N S;some=S AH M;come=K AH M;something=S AH M TH IH NG;love=L AH V;" +
            "give=G IH V;live=L IH V;gone=G AO N;goes=G OW Z;go=G OW;no=N OW;so=S OW;know=N OW;known=N OW N;now=N AW;how=HH AW;" +
            "here=HH IY R;hear=HH IY R;heard=HH ER D;heart=HH AA R T;earth=ER TH;learn=L ER N;early=ER L IY;great=G R EY T;break=B R EY K;" +
            "dead=D EH D;head=HH EH D;ready=R EH D IY;death=D EH TH;read=R IY D;friend=F R EH N D;people=P IY P AX L;woman=W UH M AX N;" +
            "women=W IH M AX N;man=M AE N;men=M EH N;child=CH AY L D;children=CH IH L D R AX N;world=W ER L D;work=W ER K;word=W ER D;" +
            "could=K UH D;would=W UH D;should=SH UH D;put=P UH T;push=P UH SH;pull=P UH L;full=F UH L;good=G UH D;look=L UH K;took=T UH K;" +
            "blood=B L AH D;flood=F L AH D;door=D AO R;poor=P UH R;any=EH N IY;many=M EH N IY;anyone=EH N IY W AH N;every=EH V R IY;" +
            "everyone=EH V R IY W AH N;everything=EH V R IY TH IH NG;very=V EH R IY;only=OW N L IY;other=AH DH ER;another=AX N AH DH ER;" +
            "mother=M AH DH ER;father=F AA DH ER;brother=B R AH DH ER;nothing=N AH TH IH NG;enough=IH N AH F;through=TH R UW;" +
            "though=DH OW;although=AO L DH OW;thought=TH AO T;laugh=L AE F;tough=T AH F;rough=R AH F;cough=K AO F;because=B IH K AO Z;" +
            "sure=SH UH R;sugar=SH UH G ER;our=AW ER;hour=AW ER;out=AW T;about=AX B AW T;around=AX R AW N D;away=AX W EY;ago=AX G OW;" +
            "again=AX G EH N;against=AX G EH N S T;alone=AX L OW N;along=AX L AO NG;alive=AX L AY V;above=AX B AH V;across=AX K R AO S;" +
            "always=AO L W EY Z;all=AO L;also=AO L S OW;almost=AO L M OW S T;ask=AE S K;water=W AO T ER;want=W AA N T;watch=W AA CH;" +
            "war=W AO R;warn=W AO R N;move=M UW V;prove=P R UW V;lose=L UW Z;use=Y UW Z;whole=HH OW L;both=B OW TH;most=M OW S T;" +
            "old=OW L D;cold=K OW L D;told=T OW L D;hold=HH OW L D;gold=G OW L D;own=OW N;show=SH OW;down=D AW N;town=T AW N;power=P AW ER;" +
            "find=F AY N D;kind=K AY N D;mind=M AY N D;wind=W IH N D;behind=B IH HH AY N D;machine=M AX SH IY N;village=V IH L IH JH;" +
            "money=M AH N IY;month=M AH N TH;front=F R AH N T;son=S AH N;won=W AH N;ton=T AH N;company=K AH M P AX N IY;honor=AA N ER;" +
            "honest=AA N IH S T;eye=AY;eyes=AY Z;buy=B AY;guy=G AY;die=D AY;lie=L AY;dying=D AY IH NG;lying=L AY IH NG;tribal=T R AY B AX L;" +
            "tribe=T R AY B;taken=T EY K AX N;nature=N EY CH ER;final=F AY N AX L;soul=S OW L;brahmin=B R AA M IH N;spirits=S P IH R IH T S;" +
            "science=S AY AX N S;scientist=S AY AX N T IH S T;quiet=K W AY AX T;business=B IH Z N IH S;busy=B IH Z IY;" +
            "mister=M IH S T ER;mr=M IH S T ER;mrs=M IH S IH Z;ms=M IH Z;dr=D AA K T ER;st=S EY N T;ok=OW K EY;okay=OW K EY;yeah=Y AE;" +
            "yes=Y EH S;hey=HH EY;hi=HH AY;uh=AH;huh=HH AH;um=AH M;hmm=HH M;hm=HH M;mm=M;mmm=M;ah=AA;oh=OW;ooh=UW;er=ER;eh=EH;ugh=AH G;" +
            "shh=SH;sh=SH;pfft=P F T;psst=P S T;grr=G R;brr=B R;tsk=T S K;ha=HH AA;gonna=G AH N AX;wanna=W AA N AX;gotta=G AA T AX;" +
            "ya=Y AX;ma'am=M AE M;c'mon=K AH M AA N;y'know=Y AX N OW;let's=L EH T S;sulik=S UW L IH K;vault=V AO L T;enclave=AA N K L EY V;" +
            "president=P R EH Z IH D EH N T;geck=G EH K;reno=R IY N OW;arroyo=AX R OY OW;real=R IY L;really=R IY L IY;idea=AY D IY AX;" +
            "area=EH R IY AX;radiation=R EY D IY EY SH AX N;stupid=S T UW P IH D;beautiful=B Y UW T IH F UH L;human=HH Y UW M AX N;evil=IY V AX L;" +
            "minute=M IH N IH T;" +
            "city=S IH T IY;pretty=P R IH T IY;little=L IH T AX L;better=B EH T ER;never=N EH V ER;ever=EH V ER;seven=S EH V AX N;" +
            "over=OW V ER;after=AE F T ER;under=AH N D ER;body=B AA D IY;probably=P R AA B AX B L IY;maybe=M EY B IY;someone=S AH M W AH N;" +
            "zero=Z IY R OW;half=HH AE F;calm=K AA M;talk=T AO K;walk=W AO K;shoes=SH UW Z;fire=F AY ER;tired=T AY ER D;captain=K AE P T AX N;" +
            "ocean=OW SH AX N;special=S P EH SH AX L;doctor=D AA K T ER;weapon=W EH P AX N;mutant=M Y UW T AX N T;ancient=EY N SH AX N T;" +
            "sorry=S AA R IY;story=S T AO R IY;touch=T AH CH;trouble=T R AH B AX L;young=Y AH NG;country=K AH N T R IY;double=D AH B AX L;" +
            "group=G R UW P;soup=S UW P;route=R UW T;bear=B EH R;wear=W EH R;tear=T EH R;swear=S W EH R;answer=AE N S ER;sword=S AO R D;" +
            "island=AY L AX N D;listen=L IH S AX N;often=AO F AX N;castle=K AE S AX L;build=B IH L D;built=B IH L T;guess=G EH S;guard=G AA R D;" +
            "guide=G AY D;guilty=G IH L T IY;knife=N AY F;knives=N AY V Z;lives=L IH V Z;wolf=W UH L F;blind=B L AY N D;wild=W AY L D;" +
            "mild=M AY L D;pint=P AY N T;ghoul=G UW L;chosen=CH OW Z AX N;spirit=S P IH R IH T;sacred=S EY K R IH D;elder=EH L D ER;" +
            "temple=T EH M P AX L;question=K W EH S CH AX N;danger=D EY N JH ER;strange=S T R EY N JH;change=CH EY N JH;angel=EY N JH AX L;" +
            "into=IH N T UW;today=T AX D EY;tomorrow=T AX M AA R OW;tonight=T AX N AY T;together=T AX G EH DH ER;us=AH S;this=DH IH S;" +
            "that=DH AE T;these=DH IY Z;those=DH OW Z;them=DH EH M;then=DH EH N;than=DH AE N;with=W IH TH;without=W IH TH AW T;thus=DH AH S;" +
            "we=W IY;he=HH IY;she=SH IY;me=M IY;be=B IY;my=M AY;by=B AY;why=W AY;try=T R AY;if=IH F;or=AO R;for=F AO R;from=F R AH M;" +
            "just=JH AH S T;but=B AH T;not=N AA T;on=AA N;got=G AA T;get=G EH T;will=W IH L;can=K AE N;an=AE N;at=AE T;in=IH N;it=IH T";
    }
}
