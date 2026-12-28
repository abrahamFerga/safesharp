fn remove_all(list: &mut Vec<i32>, mut matches: impl FnMut(i32) -> bool) -> usize {
    let before = list.len();
    list.retain(|x| !matches(*x));
    before - list.len()
}

fn main() {
    let mut list = vec![1, 2, 3];
    let removed = remove_all(&mut list, |x| {
        list.push(x);
        true
    });
    println!("{}", removed);
}
