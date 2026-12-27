# Partidas em rede

Os dois jogadores precisam da **mesma versão do YAMI** e do **mesmo `data.dat`**. Quem tiver outra versão aparece na lista como
"(other version)", sem poder entrar.

## Na mesma rede

1. Os dois abrem **Duel Mode → 2-Player Duel** e confirmam o nome.
2. Um clica em **HOST** e espera.
3. O outro clica em **GUEST**, vê o nome de quem hospedou e clica nele.

Quem ainda não escolheu um nome aparece com o de um monstro qualquer. Não podem existir duas partidas abertas com o mesmo nome: se o seu já
estiver em uso, volte e escreva outro.

Não há nada para configurar: a partida roda no computador de quem clicou em HOST. O deck é o mesmo do Single Duel. Quem sai no meio perde.

### A partida não aparece na lista

- **Firewall de quem hospeda.** Na primeira vez, o Windows pergunta se o YAMI pode usar a rede: permita, em redes privadas. À mão, libere a entrada
  em **TCP 6666** e **UDP 5181**. Quem entra não precisa liberar nada.
- **Redes diferentes.** Wi-Fi de visitantes e alguns roteadores isolam os aparelhos entre si.
- **Portas ocupadas.** Troque-as no `appsettings.json`, como abaixo.

Se a busca não funcionar na sua rede, o convidado pode escrever o endereço de quem hospeda em `MasterServer`.

## Pela internet

- **Rede virtual** (Tailscale, ZeroTier, Radmin e parecidas): os dois entram nela. Se a partida não aparecer sozinha, o convidado escreve em
  `MasterServer` o endereço do outro nessa rede.
- **Porta aberta no roteador:** quem hospeda encaminha a porta TCP 6666, e o convidado escreve em `MasterServer` o endereço público dele.
- **IPv6:** se a sua operadora não dá um IPv4 só seu (CGNAT), hospede por IPv6: não há encaminhamento de porta, mas o roteador precisa liberar a entrada na
  TCP 6666 para o seu computador. O convidado também precisa ter IPv6. Teste o seu em [test-ipv6.com](https://test-ipv6.com).
- **Servidor de partidas:** os dois apontam para o [mesmo servidor](servidor.md).

A conexão não é cifrada e não há senha: quem alcança a porta vê a partida e pode entrar nela.

## appsettings.json

Fica ao lado do executável e é lido quando o jogo abre.

```json
{
  "Online": {
    "MasterServer": "",
    "HostPort": 6666,
    "SearchPort": 5181
  }
}
```

| Campo | Efeito |
| --- | --- |
| `MasterServer` | Vazio: as partidas são abertas e procuradas na rede local. Com um endereço, HOST e GUEST usam só aquele servidor. Serve nome (`duelos.exemplo.org`), IPv4 (`192.168.0.10`) ou IPv6 (`2001:db8::10`); com porta, `duelos.exemplo.org:7000` e `[2001:db8::10]:7000`. Sem porta, vale a 6666. |
| `HostPort` | Porta TCP da partida, para quem hospeda. |
| `SearchPort` | Porta UDP da busca. Precisa ser igual para todos na rede. |

Quem hospeda no próprio computador deixa `MasterServer` vazio. `--server=ENDEREÇO` na [linha de comando](linha-de-comando.md) vale no lugar
dele, só naquela execução.

O registro de cada partida, em texto, fica em `user/match-logs` no computador de quem hospedou.
