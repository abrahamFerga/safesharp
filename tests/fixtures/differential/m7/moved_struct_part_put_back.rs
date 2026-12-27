#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<Box<Node>> }
#[derive(Default)]
struct Chain { Head: Option<Box<Node>>, Count: i32 }
#[derive(Default)]
struct Two { A: Chain, B: Chain }
impl Chain {
    fn Push(&mut self, value: i32) { self.Head = Some(Box::new(Node { Value: value, Next: self.Head.take() })); self.Count += 1; }
    fn TryPop(&mut self) -> Option<i32> {
        let node = self.Head.take()?;
        self.Head = node.Next;
        self.Count -= 1;
        Some(node.Value)
    }
    fn Reverse(&mut self) {
        let mut done = None;
        let mut rest = self.Head.take();
        while let Some(mut node) = rest { let next = node.Next; node.Next = done; done = Some(node); rest = next; }
        self.Head = done;
    }
}
fn Length(mut node: Option<Box<Node>>) -> i32 { let mut n = 0; while let Some(at) = node { n += 1; node = at.Next; } n }
fn Exchange(two: &mut Two) { let a = std::mem::take(&mut two.A); two.A = std::mem::take(&mut two.B); two.B = a; }
fn main() {
    let mut chain = Chain::default();
    for i in 0..5 { chain.Push(i); }
    chain.Reverse();
    chain.TryPop();
    let head = chain.Head;
    chain.Count += 100;
    print!("{} {}\r\n", chain.Count, Length(head));
    chain.Head = None;
    chain.Push(1);
    let mut two = Two::default();
    two.A.Push(1);
    two.B.Push(3);
    Exchange(&mut two);
    let b = two.B;
    two.B = two.A;
    two.A = b;
    two.A.Reverse();
    let rest = two.A.Head;
    print!("{} {}\r\n", Length(rest), two.A.Count);
    while two.B.TryPop().is_some() { }
}
