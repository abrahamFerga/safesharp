#![allow(unused, non_snake_case)]
struct End { Code: i32 }
struct Node { Value: i32, Next: Chain }
enum Chain { Node(Box<Node>), End(End) }
fn node(value: i32, next: Chain) -> Chain { Chain::Node(Box::new(Node { Value: value, Next: next })) }
fn Build(count: i32) -> Chain { let mut chain = Chain::End(End { Code: 9 }); for i in 1..=count { chain = node(i, chain); } chain }
fn Consume(mut chain: Chain) -> i32 {
    let mut sum = 0;
    while let Chain::Node(node) = chain { sum = sum * 10 + node.Value; chain = node.Next; }
    if let Chain::End(end) = chain { sum * 10 + end.Code } else { -1 }
}
fn Length(chain: &Chain) -> i32 { if let Chain::Node(node) = chain { 1 + Length(&node.Next) } else { 0 } }
fn Reverse(mut chain: Chain) -> Chain {
    let mut done = Chain::End(End { Code: 8 });
    while let Chain::Node(mut node) = chain { chain = node.Next; node.Next = done; done = Chain::Node(node); }
    done
}
fn Append(chain: &mut Chain, value: i32) {
    if let Chain::Node(node) = chain { Append(&mut node.Next, value); } else { *chain = node(value, Chain::End(End { Code: 7 })); }
}
fn main() {
    let mut chain = Build(5);
    print!("{}\r\n", Length(&chain));
    Append(&mut chain, 6);
    print!("{}\r\n", Length(&chain));
    print!("{}\r\n", Consume(Reverse(chain)));
}
